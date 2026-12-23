using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TerrariaModder.Core;
using TerrariaModder.Core.Events;
using TerrariaModder.Core.Logging;
using TerrariaModder.Core.Reflection;
using TerrariaModder.Core.UI;
using TerrariaModder.Core.UI.Widgets;

namespace ZazaWatch
{
	public sealed class Mod : ModBase, IModLifecycle
	{
		private static readonly string[] Tabs = { "Monitor", "Journal" };
		private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(1);
		private static Mod _instance;

		private readonly object _sync = new object();
		private readonly Dictionary<int, PlayerObservation> _alertsByPlayer =
			new Dictionary<int, PlayerObservation>();
		private readonly Dictionary<int, long> _lastInventoryTotals = new Dictionary<int, long>();
		private readonly ScrollView _journalScroll = new ScrollView();
		private readonly DraggablePanel _panel =
			new DraggablePanel("zaza-watch", "Zaza Watch", 430, 360);

		private ILogger _log;
		private Config _config;
		private Harmony _harmony;
		private FieldInfo _playersField;
		private FieldInfo _projectilesField;
		private FieldInfo _localPlayerField;
		private FieldInfo _activeField;
		private FieldInfo _projectileActiveField;
		private FieldInfo _maxMinionsField;
		private FieldInfo _nameField;
		private FieldInfo _inventoryField;
		private FieldInfo _itemTypeField;
		private FieldInfo _itemStackField;
		private FieldInfo _ownerField;
		private FieldInfo _minionSlotsField;
		private FieldInfo _lifeField;
		private FieldInfo _damageSourcePlayerField;
		private DateTime _lastScanUtc;
		private DateTime _lastInventorySampleUtc;
		private int _activeTab;
		private bool _runtimeFieldsValidated;
		private bool _scanFailureLogged;
		private bool _hasInventoryBaseline;

		public override void Initialize(ModContext context)
		{
			_instance = this;
			_log = context.Logger;
			_config = context.GetConfig<Config>();

			_panel.RegisterDrawCallback(DrawPanel);
			context.RegisterKeybind(
				"toggle-panel",
				"Toggle Zaza Watch",
				"Open or close the observation panel",
				"F7",
				_panel.Toggle);

			FrameEvents.OnPostUpdate += OnPostUpdate;
			_log.Info("Zaza Watch initialized. Press F7 to open the observation panel.");
		}

		public void OnContentReady(ModContext context)
		{
			InstallDamageHook();
			ValidateRuntimeFields();
		}

		public void OnWorldLoad()
		{
			_lastScanUtc = DateTime.MinValue;
			ClearObservations();
			ResetInventoryBaseline();
		}

		public void OnWorldUnload()
		{
			_lastScanUtc = DateTime.MinValue;
			ClearObservations();
			ResetInventoryBaseline();
		}

		public override void Unload()
		{
			FrameEvents.OnPostUpdate -= OnPostUpdate;
			_panel.UnregisterDrawCallback();
			_harmony?.UnpatchAll("com.yuryssfx.zaza-watch");
			_instance = null;
		}

		private void InstallDamageHook()
		{
			Type playerType = AccessTools.TypeByName("Terraria.Player");
			if (playerType == null)
			{
				_log.Warn("Zaza Watch could not find Terraria.Player; high-damage monitoring is unavailable.");
				return;
			}

			MethodInfo hurtMethod = null;
			foreach (MethodInfo method in playerType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
			{
				if (method.Name != "Hurt")
				{
					continue;
				}

				ParameterInfo[] parameters = method.GetParameters();
				bool hasDamage = false;
				bool hasPvp = false;
				foreach (ParameterInfo parameter in parameters)
				{
					hasDamage |= string.Equals(parameter.Name, "Damage", StringComparison.OrdinalIgnoreCase)
						&& parameter.ParameterType == typeof(int);
					hasPvp |= string.Equals(parameter.Name, "pvp", StringComparison.OrdinalIgnoreCase)
						&& parameter.ParameterType == typeof(bool);
				}

				if (hasDamage && hasPvp)
				{
					hurtMethod = method;
					break;
				}
			}

			if (hurtMethod == null)
			{
				_log.Warn("Zaza Watch could not find the expected Player.Hurt overload; high-damage monitoring is unavailable.");
				return;
			}

			_harmony = new Harmony("com.yuryssfx.zaza-watch");
			MethodInfo prefix = typeof(Mod).GetMethod(nameof(HurtPrefix), BindingFlags.NonPublic | BindingFlags.Static);
			MethodInfo postfix = typeof(Mod).GetMethod(nameof(HurtPostfix), BindingFlags.NonPublic | BindingFlags.Static);
			_harmony.Patch(
				hurtMethod,
				prefix: new HarmonyMethod(prefix),
				postfix: new HarmonyMethod(postfix));
			_log.Info("Zaza Watch installed the PvP damage observation hook.");
		}

		private void ValidateRuntimeFields()
		{
			Type mainType = AccessTools.TypeByName("Terraria.Main");
			Type playerType = AccessTools.TypeByName("Terraria.Player");
			Type projectileType = AccessTools.TypeByName("Terraria.Projectile");
			Type itemType = AccessTools.TypeByName("Terraria.Item");
			Type deathReasonType = AccessTools.TypeByName("Terraria.DataStructures.PlayerDeathReason");
			if (mainType == null || playerType == null || projectileType == null
				|| itemType == null || deathReasonType == null)
			{
				_log.Warn("Zaza Watch could not resolve Terraria runtime types; monitoring is unavailable.");
				return;
			}

			_playersField = AccessTools.Field(mainType, "player");
			_projectilesField = AccessTools.Field(mainType, "projectile");
			_localPlayerField = AccessTools.Field(mainType, "myPlayer");
			_activeField = AccessTools.Field(playerType, "active");
			_projectileActiveField = AccessTools.Field(projectileType, "active");
			_maxMinionsField = AccessTools.Field(playerType, "maxMinions");
			_nameField = AccessTools.Field(playerType, "name");
			_inventoryField = AccessTools.Field(playerType, "inventory");
			_itemTypeField = AccessTools.Field(itemType, "type");
			_itemStackField = AccessTools.Field(itemType, "stack");
			_ownerField = AccessTools.Field(projectileType, "owner");
			_minionSlotsField = AccessTools.Field(projectileType, "minionSlots");
			_lifeField = AccessTools.Field(playerType, "statLife");
			_damageSourcePlayerField = AccessTools.Field(deathReasonType, "_sourcePlayerIndex");
			if (_playersField == null || _projectilesField == null || _localPlayerField == null
				|| _activeField == null || _projectileActiveField == null
				|| _maxMinionsField == null || _nameField == null
				|| _inventoryField == null || _itemTypeField == null || _itemStackField == null
				|| _ownerField == null || _minionSlotsField == null || _lifeField == null)
			{
				_log.Warn("Zaza Watch could not resolve required Terraria fields; monitoring is unavailable.");
				return;
			}

			_runtimeFieldsValidated = true;
		}

		private void OnPostUpdate()
		{
			if (!_runtimeFieldsValidated
				|| !Game.IsClient
				|| !Game.InWorld)
			{
				return;
			}

			DateTime now = DateTime.UtcNow;
			if (now - _lastScanUtc < ScanInterval)
			{
				return;
			}

			_lastScanUtc = now;
			try
			{
				ScanRemoteMinionCounts(_config.Enabled);
			}
			catch (ArgumentException ex)
			{
				DisableMinionScan($"invalid Terraria field data: {ex.Message}");
			}
			catch (FieldAccessException ex)
			{
				DisableMinionScan($"Terraria field access failed: {ex.Message}");
			}
			catch (InvalidCastException ex)
			{
				DisableMinionScan($"unexpected Terraria field type: {ex.Message}");
			}
			catch (FormatException ex)
			{
				DisableMinionScan($"invalid Terraria numeric value: {ex.Message}");
			}
			catch (OverflowException ex)
			{
				DisableMinionScan($"out-of-range Terraria numeric value: {ex.Message}");
			}
			catch (TargetException ex)
			{
				DisableMinionScan($"Terraria field target mismatch: {ex.Message}");
			}
		}

		private void ScanRemoteMinionCounts(bool checkMinions)
		{
			Array players = _playersField.GetValue(null) as Array;

			if (players == null)
			{
				_log.Warn("Zaza Watch could not read the current player array; monitoring paused.");
				_runtimeFieldsValidated = false;
				return;
			}

			int localPlayer = (int)_localPlayerField.GetValue(null);
			float[] observedSlots = new float[players.Length];
			bool[] activePlayers = new bool[players.Length];
			string[] playerNames = new string[players.Length];
			float[] maxMinionsByPlayer = new float[players.Length];

			for (int playerIndex = 0; playerIndex < players.Length; playerIndex++)
			{
				object player = players.GetValue(playerIndex);
				if (player == null || !(bool)_activeField.GetValue(player))
				{
					continue;
				}

				activePlayers[playerIndex] = true;
				playerNames[playerIndex] = _nameField.GetValue(player) as string;
				if (checkMinions)
				{
					maxMinionsByPlayer[playerIndex] = Convert.ToSingle(
						_maxMinionsField.GetValue(player),
						CultureInfo.InvariantCulture);
				}
			}

			if (checkMinions)
			{
				Array projectiles = _projectilesField.GetValue(null) as Array;
				if (projectiles == null)
				{
					DisableMinionScan("Terraria projectile array is unavailable.");
					return;
				}

				for (int projectileIndex = 0; projectileIndex < projectiles.Length; projectileIndex++)
				{
					object projectile = projectiles.GetValue(projectileIndex);
					if (projectile == null || !(bool)_projectileActiveField.GetValue(projectile))
					{
						continue;
					}

					int owner = (int)_ownerField.GetValue(projectile);
					if (owner < 0 || owner >= observedSlots.Length || !activePlayers[owner])
					{
						continue;
					}

					float minionSlots = Convert.ToSingle(_minionSlotsField.GetValue(projectile), CultureInfo.InvariantCulture);
					if (minionSlots > 0f)
					{
						observedSlots[owner] += minionSlots;
					}
				}
			}

			RemoveDisconnectedPlayers(activePlayers);
			if (!checkMinions)
			{
				ScanLocalInventory(players, reportChanges: false);
				return;
			}

			for (int playerIndex = 0; playerIndex < players.Length; playerIndex++)
			{
				if (!activePlayers[playerIndex] || playerIndex == localPlayer)
				{
					continue;
				}

				object player = players.GetValue(playerIndex);
				float maxMinions = maxMinionsByPlayer[playerIndex];
				float allowedSlots = maxMinions + _config.MinionSlotAllowance;
				if (observedSlots[playerIndex] > allowedSlots)
				{
					string playerName = string.IsNullOrWhiteSpace(playerNames[playerIndex])
						? $"Player {playerIndex}"
						: playerNames[playerIndex];
					RecordObservation(
						playerIndex,
						playerName,
						"Minion capacity",
						$"{observedSlots[playerIndex]:0.##} slots observed; reported capacity {maxMinions:0.##} + allowance {_config.MinionSlotAllowance}");
				}
			}

			ScanLocalInventory(players, reportChanges: true);
		}

		private void ScanLocalInventory(Array players, bool reportChanges)
		{
			int localPlayerIndex = (int)_localPlayerField.GetValue(null);
			if (localPlayerIndex < 0 || localPlayerIndex >= players.Length)
			{
				ResetInventoryBaseline();
				return;
			}

			object player = players.GetValue(localPlayerIndex);
			if (player == null || !(bool)_activeField.GetValue(player))
			{
				ResetInventoryBaseline();
				return;
			}

			Array inventory = _inventoryField.GetValue(player) as Array;
			if (inventory == null)
			{
				ResetInventoryBaseline();
				return;
			}

			var currentTotals = new Dictionary<int, long>();
			int slotCount = Math.Min(50, inventory.Length);
			for (int slot = 0; slot < slotCount; slot++)
			{
				object item = inventory.GetValue(slot);
				if (item == null)
				{
					continue;
				}

				int itemType = (int)_itemTypeField.GetValue(item);
				int stack = (int)_itemStackField.GetValue(item);
				if (itemType <= 0 || stack <= 0)
				{
					continue;
				}

				currentTotals.TryGetValue(itemType, out long total);
				currentTotals[itemType] = total + stack;
			}

			DateTime now = DateTime.UtcNow;
			if (_hasInventoryBaseline)
			{
				double elapsedSeconds = (now - _lastInventorySampleUtc).TotalSeconds;
				if (reportChanges && elapsedSeconds > 0)
				{
					foreach (KeyValuePair<int, long> current in currentTotals)
					{
						_lastInventoryTotals.TryGetValue(current.Key, out long previous);
						long increase = current.Value - previous;
						double perSecond = increase / elapsedSeconds;
						if (increase > 0 && perSecond >= _config.InventoryIncreaseThreshold)
						{
							string playerName = _nameField.GetValue(player) as string;
							if (string.IsNullOrWhiteSpace(playerName))
							{
								playerName = $"Player {localPlayerIndex}";
							}

							RecordObservation(
								localPlayerIndex,
								playerName,
								"Large inventory increase",
								$"item ID {current.Key} increased by {increase} in {elapsedSeconds:0.0}s ({perSecond:0}/s); this client can only inspect its own inventory");
						}
					}
				}
			}

			_lastInventoryTotals.Clear();
			foreach (KeyValuePair<int, long> current in currentTotals)
			{
				_lastInventoryTotals.Add(current.Key, current.Value);
			}
			_lastInventorySampleUtc = now;
			_hasInventoryBaseline = true;
		}

		private void ResetInventoryBaseline()
		{
			_lastInventoryTotals.Clear();
			_lastInventorySampleUtc = DateTime.MinValue;
			_hasInventoryBaseline = false;
		}

		private static void HurtPrefix(object __instance, object[] __args, MethodBase __originalMethod, ref int __state)
		{
			__state = -1;
			Mod instance = _instance;
			if (instance == null || instance._config == null || !instance._config.Enabled || !Game.IsClient)
			{
				return;
			}

			try
			{
				int pvpIndex = FindParameterIndex(__originalMethod, "pvp");
				if (pvpIndex < 0 || __args[pvpIndex] is not bool isPvp || !isPvp)
				{
					return;
				}

				if (instance._lifeField != null)
				{
					__state = (int)instance._lifeField.GetValue(__instance);
				}
			}
			catch (ArgumentException ex)
			{
				instance.LogHookFailure("PvP damage pre-check", ex);
			}
			catch (FieldAccessException ex)
			{
				instance.LogHookFailure("PvP damage pre-check", ex);
			}
			catch (InvalidCastException ex)
			{
				instance.LogHookFailure("PvP damage pre-check", ex);
			}
			catch (TargetException ex)
			{
				instance.LogHookFailure("PvP damage pre-check", ex);
			}
		}

		private static void HurtPostfix(object __instance, object[] __args, MethodBase __originalMethod, int __state)
		{
			Mod instance = _instance;
			if (instance == null || __state < 0 || instance._config == null || !instance._config.Enabled)
			{
				return;
			}

			try
			{
				int pvpIndex = FindParameterIndex(__originalMethod, "pvp");
				if (pvpIndex < 0 || __args[pvpIndex] is not bool isPvp || !isPvp
					|| instance._lifeField == null)
				{
					return;
				}

				int lifeAfter = (int)instance._lifeField.GetValue(__instance);
				int actualDamage = Math.Max(0, __state - lifeAfter);
				if (actualDamage < instance._config.DamageThreshold)
				{
					return;
				}

				int damageSourceIndex = FindParameterIndex(__originalMethod, "damageSource");
				object damageSource = damageSourceIndex >= 0 ? __args[damageSourceIndex] : null;
				int attackerIndex = instance._damageSourcePlayerField != null && damageSource != null
					? (int)instance._damageSourcePlayerField.GetValue(damageSource)
					: -1;
				string attackerName = instance.GetPlayerName(attackerIndex);
				string victimName = instance._nameField?.GetValue(__instance) as string;
				if (string.IsNullOrWhiteSpace(victimName))
				{
					victimName = "local player";
				}

				int critIndex = FindParameterIndex(__originalMethod, "Crit");
				bool critical = critIndex >= 0 && __args[critIndex] is bool crit && crit;
				instance.RecordObservation(
					attackerIndex,
					attackerName,
					"High PvP damage",
					$"{actualDamage} actual damage to {victimName}{(critical ? " (critical)" : "")}");
			}
			catch (ArgumentException ex)
			{
				instance.LogHookFailure("PvP damage check", ex);
			}
			catch (FieldAccessException ex)
			{
				instance.LogHookFailure("PvP damage check", ex);
			}
			catch (InvalidCastException ex)
			{
				instance.LogHookFailure("PvP damage check", ex);
			}
			catch (TargetException ex)
			{
				instance.LogHookFailure("PvP damage check", ex);
			}
		}

		private string GetPlayerName(int playerIndex)
		{
			Array players = _playersField?.GetValue(null) as Array;
			if (players != null && playerIndex >= 0 && playerIndex < players.Length)
			{
				object player = players.GetValue(playerIndex);
				if (player != null)
				{
					string name = _nameField?.GetValue(player) as string;
					if (!string.IsNullOrWhiteSpace(name))
					{
						return name;
					}
				}
			}

			return playerIndex >= 0 ? $"Player {playerIndex}" : "Unknown player";
		}

		private void RecordObservation(int playerIndex, string playerName, string category, string details)
		{
			if (playerIndex < 0)
			{
				return;
			}

			DateTime now = DateTime.UtcNow;
			string entry;
			lock (_sync)
			{
				if (_alertsByPlayer.ContainsKey(playerIndex))
				{
					return;
				}

				entry = $"[{now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} UTC] {playerName} — {category}: {details}";
				_alertsByPlayer.Add(playerIndex, new PlayerObservation(entry));
			}

			try
			{
				_log.Warn(entry);
				string logDirectory = Path.Combine(
					AppDomain.CurrentDomain.BaseDirectory,
					"TerrariaModder",
					"core",
					"logs");
				Directory.CreateDirectory(logDirectory);
				string logFile = Path.Combine(
					logDirectory,
					$"zaza-watch-{now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.log");
				File.AppendAllText(logFile, entry + Environment.NewLine);
			}
			catch (IOException ex)
			{
				LogHookFailure("observation journal write", ex);
			}
			catch (UnauthorizedAccessException ex)
			{
				LogHookFailure("observation journal write", ex);
			}
			catch (ArgumentException ex)
			{
				LogHookFailure("observation journal write", ex);
			}
		}

		private void RemoveDisconnectedPlayers(bool[] activePlayers)
		{
			lock (_sync)
			{
				List<int> disconnected = null;
				foreach (int playerIndex in _alertsByPlayer.Keys)
				{
					if (playerIndex >= activePlayers.Length || !activePlayers[playerIndex])
					{
						if (disconnected == null)
						{
							disconnected = new List<int>();
						}
						disconnected.Add(playerIndex);
					}
				}

				if (disconnected != null)
				{
					foreach (int playerIndex in disconnected)
					{
						_alertsByPlayer.Remove(playerIndex);
					}
				}
			}
		}

		private void ClearObservations()
		{
			lock (_sync)
			{
				_alertsByPlayer.Clear();
			}
		}

		private void DisableMinionScan(string reason)
		{
			_runtimeFieldsValidated = false;
			if (_scanFailureLogged)
			{
				return;
			}

			_scanFailureLogged = true;
			_log.Warn($"Zaza Watch paused minion monitoring: {reason}");
		}

		private void LogHookFailure(string operation, Exception ex)
		{
			_log?.Warn($"Zaza Watch {operation} failed safely: {ex.Message}");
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

			if (_activeTab == 0)
			{
				layout.SectionHeader("Client-side monitor");
				layout.Label("Checks remote minion projectile slots once per second.");
				layout.Label("Checks your main inventory for increases of 1000+ items per second.");
				layout.Label("High PvP damage is measured on this client when you are hit.");
				layout.Label("Observations are hints, not proof of cheating.");
				if (layout.Toggle("Enable monitoring", _config.Enabled))
				{
					_config.Enabled = !_config.Enabled;
					_config.Save();
				}
				layout.Label($"Damage alert threshold: {_config.DamageThreshold}");
				layout.Label($"Minion slot allowance: +{_config.MinionSlotAllowance}");
				layout.Label($"Inventory increase threshold: {_config.InventoryIncreaseThreshold}/s (local inventory only)");
				layout.Label("One alert per player stays here until they leave.");
			}
			else
			{
				layout.SectionHeader("Players with active alerts");
				lock (_sync)
				{
					List<PlayerObservation> alerts = new List<PlayerObservation>(_alertsByPlayer.Values);
					int rowHeight = 38;
					int availableHeight = Math.Max(0, _panel.ContentHeight - 70);
					if (alerts.Count == 0)
					{
						layout.Label("No observations yet.");
					}
					_journalScroll.Begin(
						layout.X,
						layout.CurrentY,
						layout.Width,
						availableHeight,
						alerts.Count * rowHeight);
					for (int i = 0; i < alerts.Count; i++)
					{
						int rowY = i * rowHeight;
						if (_journalScroll.IsVisible(rowY, rowHeight))
						{
							string text = TextUtil.Truncate(alerts[i].Message, _journalScroll.ContentWidth);
							UIRenderer.DrawText(
								text,
								_journalScroll.ContentX,
								_journalScroll.ContentY + rowY + 12,
								UIColors.Text);
						}
					}
					_journalScroll.End();
				}
			}

			_panel.EndDraw();
		}

		private static int FindParameterIndex(MethodBase method, string name)
		{
			ParameterInfo[] parameters = method.GetParameters();
			for (int i = 0; i < parameters.Length; i++)
			{
				if (string.Equals(parameters[i].Name, name, StringComparison.OrdinalIgnoreCase))
				{
					return i;
				}
			}

			return -1;
		}

		private sealed class PlayerObservation
		{
			public PlayerObservation(string message)
			{
				Message = message;
			}

			public string Message { get; }
		}
	}
}
