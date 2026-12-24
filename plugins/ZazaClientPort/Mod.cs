using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using TerrariaModder.Core;
using TerrariaModder.Core.Events;
using TerrariaModder.Core.Logging;
using TerrariaModder.Core.Reflection;
using TerrariaModder.Core.UI;
using TerrariaModder.Core.UI.Widgets;

namespace ZazaClientPort
{
	public sealed class Mod : ModBase, IModLifecycle
	{
		private static readonly string[] Tabs = { "Player", "Travel", "Players" };
		private readonly DraggablePanel _panel =
			new DraggablePanel("zaza-client-port", "Zaza Client", 420, 360);

		private ILogger _log;
		private Config _config;
		private int _activeTab;
		private FieldInfo _playerArrayField;
		private FieldInfo _localPlayerIndexField;
		private FieldInfo _playerActiveField;
		private FieldInfo _playerNameField;
		private FieldInfo _playerPositionField;
		private FieldInfo _godModeField;
		private FieldInfo _manaField;
		private FieldInfo _maxManaField;
		private FieldInfo _deadField;
		private FieldInfo _respawnTimerField;
		private FieldInfo _maxMinionsField;
		private int? _originalMinionCapacity;
		private bool _runtimeReady;
		private bool _fieldFailureLogged;

		public override void Initialize(ModContext context)
		{
			_log = context.Logger;
			_config = context.GetConfig<Config>();
			_panel.RegisterDrawCallback(DrawPanel);
			context.RegisterKeybind(
				"toggle-panel",
				"Toggle Zaza Client Panel",
				"Open or close the client feature panel",
				"F7",
				_panel.Toggle);
			FrameEvents.OnPostUpdate += OnPostUpdate;
			_log.Info("Zaza Client Port initialized. Press F7 to open the panel.");
		}

		public void OnContentReady(ModContext context)
		{
			ResolveRuntimeFields();
		}

		public void OnWorldLoad()
		{
			_originalMinionCapacity = null;
		}

		public void OnWorldUnload()
		{
			RestoreMinionCapacity();
		}

		public override void Unload()
		{
			FrameEvents.OnPostUpdate -= OnPostUpdate;
			_panel.UnregisterDrawCallback();
			RestoreMinionCapacity();
		}

		private void ResolveRuntimeFields()
		{
			Type mainType = AccessTools.TypeByName("Terraria.Main");
			Type playerType = AccessTools.TypeByName("Terraria.Player");
			if (mainType == null || playerType == null)
			{
				_log.Warn("Zaza Client Port could not find Terraria runtime types.");
				return;
			}

			_playerArrayField = AccessTools.Field(mainType, "player");
			_localPlayerIndexField = AccessTools.Field(mainType, "myPlayer");
			_playerActiveField = AccessTools.Field(playerType, "active");
			_playerNameField = AccessTools.Field(playerType, "name");
			_playerPositionField = AccessTools.Field(playerType, "position");
			_godModeField = AccessTools.Field(playerType, "creativeGodMode");
			_manaField = AccessTools.Field(playerType, "statMana");
			_maxManaField = AccessTools.Field(playerType, "statManaMax2");
			_deadField = AccessTools.Field(playerType, "dead");
			_respawnTimerField = AccessTools.Field(playerType, "respawnTimer");
			_maxMinionsField = AccessTools.Field(playerType, "maxMinions");

			if (_playerArrayField == null || _localPlayerIndexField == null
				|| _playerActiveField == null || _playerNameField == null
				|| _playerPositionField == null || _manaField == null
				|| _maxManaField == null || _deadField == null
				|| _respawnTimerField == null || _maxMinionsField == null)
			{
				_log.Warn("Zaza Client Port could not resolve one or more Terraria fields. Some features will be unavailable.");
				return;
			}

			_runtimeReady = true;
		}

		private void OnPostUpdate()
		{
			if (!_runtimeReady || !Game.IsClient || !Game.InWorld)
			{
				return;
			}

			try
			{
				object player = GetLocalPlayer();
				if (player == null)
				{
					return;
				}

				if (_config.GodMode && _godModeField != null)
				{
					_godModeField.SetValue(player, true);
				}

				if (_config.InfiniteMana)
				{
					int maximum = (int)_maxManaField.GetValue(player);
					_manaField.SetValue(player, maximum);
				}

				if (_config.InstantRespawn
					&& (bool)_deadField.GetValue(player)
					&& (int)_respawnTimerField.GetValue(player) > 0)
				{
					_respawnTimerField.SetValue(player, 0);
				}

				ApplyMinionCapacity(player);
			}
			catch (ArgumentException ex)
			{
				LogFieldFailure($"Terraria field value mismatch: {ex.Message}");
			}
			catch (FieldAccessException ex)
			{
				LogFieldFailure($"Terraria field access failed: {ex.Message}");
			}
			catch (InvalidCastException ex)
			{
				LogFieldFailure($"Unexpected Terraria field type: {ex.Message}");
			}
		}

		private void ApplyMinionCapacity(object player)
		{
			if (!_config.InfiniteMinions)
			{
				RestoreMinionCapacity();
				return;
			}

			int current = Convert.ToInt32(_maxMinionsField.GetValue(player), CultureInfo.InvariantCulture);
			if (!_originalMinionCapacity.HasValue)
			{
				_originalMinionCapacity = current;
			}

			int requested = Math.Max(current, _config.MinionCapacity);
			if (current != requested)
			{
				_maxMinionsField.SetValue(player, Convert.ChangeType(
					requested,
					_maxMinionsField.FieldType,
					CultureInfo.InvariantCulture));
			}
		}

		private void RestoreMinionCapacity()
		{
			if (!_originalMinionCapacity.HasValue || !_runtimeReady || _maxMinionsField == null)
			{
				_originalMinionCapacity = null;
				return;
			}

			object player = GetLocalPlayer();
			if (player != null)
			{
				_maxMinionsField.SetValue(player, Convert.ChangeType(
					_originalMinionCapacity.Value,
					_maxMinionsField.FieldType,
					CultureInfo.InvariantCulture));
			}

			_originalMinionCapacity = null;
		}

		private object GetLocalPlayer()
		{
			Array players = _playerArrayField?.GetValue(null) as Array;
			if (players == null || _localPlayerIndexField == null)
			{
				return null;
			}

			int index = (int)_localPlayerIndexField.GetValue(null);
			return index >= 0 && index < players.Length ? players.GetValue(index) : null;
		}

		private void TeleportToWorldSpawn()
		{
			Type mainType = AccessTools.TypeByName("Terraria.Main");
			object player = GetLocalPlayer();
			FieldInfo spawnXField = mainType == null ? null : AccessTools.Field(mainType, "spawnTileX");
			FieldInfo spawnYField = mainType == null ? null : AccessTools.Field(mainType, "spawnTileY");
			if (player == null || spawnXField == null || spawnYField == null || _playerPositionField == null)
			{
				_log.Warn("Zaza Client Port could not resolve the world spawn position.");
				return;
			}

			int x = (int)spawnXField.GetValue(null) * 16;
			int y = (int)spawnYField.GetValue(null) * 16;
			Type vectorType = _playerPositionField.FieldType;
			ConstructorInfo constructor = vectorType.GetConstructor(new[] { typeof(float), typeof(float) });
			if (constructor == null)
			{
				_log.Warn("Zaza Client Port could not create a Terraria position value.");
				return;
			}

			_playerPositionField.SetValue(player, constructor.Invoke(new object[] { (float)x, (float)y }));
		}

		private void DrawPanel()
		{
			if (!_panel.BeginDraw())
			{
				return;
			}

			_activeTab = TabBar.Draw(
				_panel.ContentX,
				_panel.ContentY,
				_panel.ContentWidth,
				Tabs,
				_activeTab,
				height: 28);

			var layout = new StackLayout(
				_panel.ContentX,
				_panel.ContentY + 34,
				_panel.ContentWidth,
				spacing: 6);

			switch (_activeTab)
			{
				case 0:
					layout.SectionHeader("Local player");
					DrawToggle(ref layout, "God mode", _config.GodMode, value => _config.GodMode = value);
					DrawToggle(ref layout, "Infinite mana", _config.InfiniteMana, value => _config.InfiniteMana = value);
					DrawToggle(ref layout, "Instant respawn", _config.InstantRespawn, value => _config.InstantRespawn = value);
					DrawToggle(ref layout, "Infinite minions", _config.InfiniteMinions, value => _config.InfiniteMinions = value);
					layout.Label($"Minion slot capacity: {_config.MinionCapacity}");
					layout.Label("These toggles affect your local client/player state.");
					break;

				case 1:
					layout.SectionHeader("Travel");
					if (layout.Button("Teleport to world spawn"))
					{
						TeleportToWorldSpawn();
					}
					layout.Label("Other legacy movement and map-camera behavior needs individual porting.");
					break;

				default:
					DrawPlayers(layout);
					break;
			}

			_panel.EndDraw();
		}

		private void DrawToggle(ref StackLayout layout, string label, bool value, Action<bool> setValue)
		{
			if (layout.Toggle(label, value))
			{
				setValue(!value);
				_config.Save();
				if (label == "Infinite minions" && value)
				{
					RestoreMinionCapacity();
				}
			}
		}

		private void DrawPlayers(StackLayout layout)
		{
			layout.SectionHeader("Player tracker");
			DrawToggle(ref layout, "Track players", _config.TrackPlayers, value => _config.TrackPlayers = value);
			if (!_config.TrackPlayers)
			{
				layout.Label("Player list is hidden.");
				return;
			}

			Array players = _playerArrayField?.GetValue(null) as Array;
			if (players == null)
			{
				layout.Label("Player data is unavailable.");
				return;
			}

			int shown = 0;
			for (int i = 0; i < players.Length && shown < 8; i++)
			{
				object player = players.GetValue(i);
				if (player == null || !(bool)_playerActiveField.GetValue(player))
				{
					continue;
				}

				string name = _playerNameField.GetValue(player) as string;
				object position = _playerPositionField.GetValue(player);
				Type positionType = position.GetType();
				FieldInfo xField = AccessTools.Field(positionType, "X");
				FieldInfo yField = AccessTools.Field(positionType, "Y");
				if (xField == null || yField == null)
				{
					continue;
				}

				float x = Convert.ToSingle(xField.GetValue(position), CultureInfo.InvariantCulture);
				float y = Convert.ToSingle(yField.GetValue(position), CultureInfo.InvariantCulture);
				layout.Label($"{(string.IsNullOrWhiteSpace(name) ? $"Player {i}" : name)}: {x / 16f:0}, {y / 16f:0}");
				shown++;
			}

			if (shown == 0)
			{
				layout.Label("No active players found.");
			}
		}

		private void LogFieldFailure(string message)
		{
			_runtimeReady = false;
			if (_fieldFailureLogged)
			{
				return;
			}

			_fieldFailureLogged = true;
			_log.Warn($"Zaza Client Port paused runtime features: {message}");
		}
	}
}
