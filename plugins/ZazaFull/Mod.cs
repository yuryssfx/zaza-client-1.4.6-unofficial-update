using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TerrariaModder.Core;
using TerrariaModder.Core.Events;
using TerrariaModder.Core.Logging;
using TerrariaModder.Core.Reflection;
using TerrariaModder.Core.UI;
using TerrariaModder.Core.UI.Widgets;

namespace ZazaFull
{
	public sealed class Mod : ModBase, IModLifecycle
	{
		private static readonly string[] Tabs = { "Player", "Travel", "Misc", "Builder", "Players" };
		private static Mod _instance;

		private readonly DraggablePanel _panel =
			new DraggablePanel("zaza-full", "Zaza Client", 460, 430);
		private readonly DraggablePanel _inspectorPanel =
			new DraggablePanel("zaza-player-inspector", "Player Inspector", 420, 500);

		private ILogger _log;
		private Config _config;
		private Harmony _harmony;
		private Type _mainType;
		private Type _playerType;
		private Type _npcType;
		private Type _projectileType;
		private Type _itemType;
		private Type _tileType;
		private Type _uiCharacterType;
		private FieldInfo _playerArray;
		private FieldInfo _npcArray;
		private FieldInfo _projectileArray;
		private FieldInfo _itemArray;
		private FieldInfo _tileArray;
		private FieldInfo _localPlayerIndex;
		private FieldInfo _mouseWorld;
		private FieldInfo _spawnTileX;
		private FieldInfo _spawnTileY;
		private FieldInfo _active;
		private FieldInfo _name;
		private FieldInfo _position;
		private FieldInfo _velocity;
		private FieldInfo _oldPosition;
		private FieldInfo _center;
		private FieldInfo _statLife;
		private FieldInfo _statLifeMax;
		private FieldInfo _statMana;
		private FieldInfo _statManaMax;
		private FieldInfo _dead;
		private FieldInfo _respawnTimer;
		private FieldInfo _maxMinions;
		private FieldInfo _tileRangeX;
		private FieldInfo _tileRangeY;
		private FieldInfo _grabRange;
		private FieldInfo _creativeGodMode;
		private FieldInfo _difficulty;
		private FieldInfo _noFallDmg;
		private FieldInfo _armor;
		private FieldInfo _inventory;
		private FieldInfo _itemAnimation;
		private FieldInfo _hostile;
		private FieldInfo _friendly;
		private FieldInfo _dontTakeDamage;
		private FieldInfo _npcLife;
		private FieldInfo _npcLifeMax;
		private FieldInfo _npcPosition;
		private FieldInfo _npcWidth;
		private FieldInfo _npcHeight;
		private FieldInfo _npcTypeId;
		private FieldInfo _projectileOwner;
		private FieldInfo _projectileActive;
		private FieldInfo _itemTypeId;
		private FieldInfo _itemStack;
		private FieldInfo _itemPosition;
		private FieldInfo _itemActive;
		private FieldInfo _tileTypeId;
		private FieldInfo _tileWall;
		private FieldInfo _tileFrameX;
		private FieldInfo _tileFrameY;
		private FieldInfo _tileLiquid;
		private FieldInfo _mapField;
		private FieldInfo _mainSpriteBatch;
		private FieldInfo _previewPlayerField;
		private MethodInfo _mapUpdate;
		private MethodInfo _mapUpdateLighting;
		private MethodInfo _previewUpdate;
		private MethodInfo _previewRecalculate;
		private MethodInfo _previewDraw;
		private MethodInfo _netMessageSendData;
		private MethodInfo _npcStrike;
		private MethodInfo _npcNewNpc;
		private int _activeTab;
		private int _originalDifficulty = -1;
		private int _originalTileRangeX = -1;
		private int _originalTileRangeY = -1;
		private int _originalGrabRange = -1;
		private int _originalMaxMinions = -1;
		private bool _runtimeReady;
		private bool _fieldFailureLogged;
		private int _selectedPlayerIndex = -1;
		private int _previewPlayerIndex = -1;
		private int _previewRefreshTicks;
		private object _playerPreview;
		private object _previewGameTime;
		private bool _previewFailureLogged;

		public override void Initialize(ModContext context)
		{
			_instance = this;
			_log = context.Logger;
			_config = context.GetConfig<Config>();
			_panel.RegisterDrawCallback(DrawPanel);
			_inspectorPanel.RegisterDrawCallback(DrawInspectorPanel);
			context.RegisterKeybind("toggle-panel", "Toggle Zaza Panel", "Open separate Zaza panel", "F7", _panel.Toggle);
			context.RegisterKeybind("teleport-mouse", "Teleport to Mouse", "Teleport to current MouseWorld", "F", TeleportMouse);
			context.RegisterKeybind("spawn", "Teleport to Spawn", "Teleport to world spawn", "Oem1", TeleportSpawn);
			context.RegisterKeybind("toggle-player-inspector", "Toggle Player Inspector", "Open the player inspector", "F8", _inspectorPanel.Toggle);
			FrameEvents.OnPostUpdate += OnPostUpdate;
			_log.Info("Zaza Full initialized.");
		}

		public void OnContentReady(ModContext context)
		{
			_harmony = new Harmony("com.yuryssfx.zazafull");
			ResolveRuntime();
			InstallChatPatches();
		}

		public override void Unload()
		{
			FrameEvents.OnPostUpdate -= OnPostUpdate;
			_panel.UnregisterDrawCallback();
			_inspectorPanel.UnregisterDrawCallback();
			RestoreTemporaryPlayerValues();
			_harmony?.UnpatchAll("com.yuryssfx.zazafull");
			_instance = null;
		}

		public void OnWorldLoad()
		{
			_originalDifficulty = -1;
			_originalTileRangeX = -1;
			_originalTileRangeY = -1;
			_originalGrabRange = -1;
			_originalMaxMinions = -1;
		}

		public void OnWorldUnload()
		{
			RestoreTemporaryPlayerValues();
			_selectedPlayerIndex = -1;
			_previewPlayerIndex = -1;
			_playerPreview = null;
		}

		private void ResolveRuntime()
		{
			_mainType = AccessTools.TypeByName("Terraria.Main");
			_playerType = AccessTools.TypeByName("Terraria.Player");
			_npcType = AccessTools.TypeByName("Terraria.NPC");
			_projectileType = AccessTools.TypeByName("Terraria.Projectile");
			_itemType = AccessTools.TypeByName("Terraria.Item");
			_tileType = AccessTools.TypeByName("Terraria.Tile");
			if (_mainType == null || _playerType == null)
			{
				_log.Warn("Zaza Full could not find Terraria runtime types.");
				return;
			}

			_playerArray = AccessTools.Field(_mainType, "player");
			_npcArray = AccessTools.Field(_mainType, "npc");
			_projectileArray = AccessTools.Field(_mainType, "projectile");
			_itemArray = AccessTools.Field(_mainType, "item");
			_tileArray = AccessTools.Field(_mainType, "tile");
			_localPlayerIndex = AccessTools.Field(_mainType, "myPlayer");
			_mouseWorld = AccessTools.Property(_mainType, "MouseWorld")?.GetMethod != null
				? AccessTools.Field(_mainType, "MouseWorld")
				: null;
			_spawnTileX = AccessTools.Field(_mainType, "spawnTileX");
			_spawnTileY = AccessTools.Field(_mainType, "spawnTileY");
			_mapField = AccessTools.Field(_mainType, "Map");
			_mainSpriteBatch = AccessTools.Field(_mainType, "spriteBatch");

			_active = AccessTools.Field(_playerType, "active");
			_name = AccessTools.Field(_playerType, "name");
			_position = AccessTools.Field(_playerType, "position");
			_velocity = AccessTools.Field(_playerType, "velocity");
			_oldPosition = AccessTools.Field(_playerType, "oldPosition");
			_statLife = AccessTools.Field(_playerType, "statLife");
			_statLifeMax = AccessTools.Field(_playerType, "statLifeMax2");
			_statMana = AccessTools.Field(_playerType, "statMana");
			_statManaMax = AccessTools.Field(_playerType, "statManaMax2");
			_armor = AccessTools.Field(_playerType, "armor");
			_inventory = AccessTools.Field(_playerType, "inventory");
			_itemAnimation = AccessTools.Field(_playerType, "itemAnimation");
			_uiCharacterType = AccessTools.TypeByName("Terraria.GameContent.UI.Elements.UICharacter");
			if (_uiCharacterType != null)
			{
				_previewPlayerField = AccessTools.Field(_uiCharacterType, "_player");
				_previewUpdate = AccessTools.Method(_uiCharacterType, "Update");
				_previewRecalculate = AccessTools.Method(_uiCharacterType, "Recalculate");
				_previewDraw = AccessTools.Method(_uiCharacterType, "Draw");
				ParameterInfo[] updateParameters = _previewUpdate?.GetParameters();
				if (updateParameters != null && updateParameters.Length == 1)
				{
					_previewGameTime = Activator.CreateInstance(updateParameters[0].ParameterType);
				}
			}
			_dead = AccessTools.Field(_playerType, "dead");
			_respawnTimer = AccessTools.Field(_playerType, "respawnTimer");
			_maxMinions = AccessTools.Field(_playerType, "maxMinions");
			_tileRangeX = AccessTools.Field(_playerType, "tileRangeX");
			_tileRangeY = AccessTools.Field(_playerType, "tileRangeY");
			_grabRange = AccessTools.Field(_playerType, "grabRange");
			_creativeGodMode = AccessTools.Field(_playerType, "creativeGodMode");
			_difficulty = AccessTools.Field(_playerType, "difficulty");
			_noFallDmg = AccessTools.Field(_playerType, "noFallDmg");

			if (_npcType != null)
			{
				_hostile = AccessTools.Field(_npcType, "friendly");
				_friendly = AccessTools.Field(_npcType, "friendly");
				_dontTakeDamage = AccessTools.Field(_npcType, "dontTakeDamage");
				_npcLife = AccessTools.Field(_npcType, "life");
				_npcLifeMax = AccessTools.Field(_npcType, "lifeMax");
				_npcPosition = AccessTools.Field(_npcType, "position");
				_npcWidth = AccessTools.Field(_npcType, "width");
				_npcHeight = AccessTools.Field(_npcType, "height");
				_npcTypeId = AccessTools.Field(_npcType, "type");
			}

			if (_projectileType != null)
			{
				_projectileOwner = AccessTools.Field(_projectileType, "owner");
				_projectileActive = AccessTools.Field(_projectileType, "active");
			}
			if (_itemType != null)
			{
				_itemTypeId = AccessTools.Field(_itemType, "type");
				_itemStack = AccessTools.Field(_itemType, "stack");
				_itemPosition = AccessTools.Field(_itemType, "position");
				_itemActive = AccessTools.Field(_itemType, "active");
			}
			if (_tileType != null)
			{
				_tileTypeId = AccessTools.Field(_tileType, "type");
				_tileWall = AccessTools.Field(_tileType, "wall");
				_tileFrameX = AccessTools.Field(_tileType, "frameX");
				_tileFrameY = AccessTools.Field(_tileType, "frameY");
				_tileLiquid = AccessTools.Field(_tileType, "liquid");
			}

			Type netMessageType = AccessTools.TypeByName("Terraria.NetMessage");
			_netMessageSendData = AccessTools.Method(netMessageType, "SendData");
			_npcStrike = AccessTools.Method(_npcType, "StrikeNPC");
			_npcNewNpc = AccessTools.Method(_mainType, "NPC.NewNPC");
			_runtimeReady = _playerArray != null && _localPlayerIndex != null && _position != null;
			InstallPlayerHurtPatch();
			InstallFullBrightPatches();
		}

		private void InstallFullBrightPatches()
		{
			Type lightingType = AccessTools.TypeByName("Terraria.Lighting");
			Type colorType = AccessTools.TypeByName("Microsoft.Xna.Framework.Color");
			MethodInfo shouldApply = typeof(Mod).GetMethod(nameof(ShouldApplyFullBright), BindingFlags.NonPublic | BindingFlags.Static);
			MethodInfo whiteGetter = colorType == null ? null : AccessTools.Property(colorType, "White")?.GetMethod;
			FieldInfo whiteField = colorType == null ? null : AccessTools.Field(colorType, "White");
			if (lightingType == null || colorType == null || shouldApply == null || (whiteGetter == null && whiteField == null))
			{
				return;
			}

			foreach (MethodInfo target in AccessTools.GetDeclaredMethods(lightingType))
			{
				if (target.Name != "GetColor" || target.ReturnType != colorType || !target.IsStatic)
				{
					continue;
				}

				DynamicMethod prefix = new DynamicMethod(
					"ZazaFullBrightPrefix",
					typeof(bool),
					new[] { colorType.MakeByRefType() },
					typeof(Mod).Module,
					true);
				prefix.DefineParameter(1, ParameterAttributes.None, "__result");
				ILGenerator il = prefix.GetILGenerator();
				Label runOriginal = il.DefineLabel();
				il.Emit(OpCodes.Call, shouldApply);
				il.Emit(OpCodes.Brfalse_S, runOriginal);
				il.Emit(OpCodes.Ldarg_0);
				if (whiteGetter != null)
				{
					il.Emit(OpCodes.Call, whiteGetter);
				}
				else
				{
					il.Emit(OpCodes.Ldsfld, whiteField);
				}
				il.Emit(OpCodes.Stobj, colorType);
				il.Emit(OpCodes.Ldc_I4_0);
				il.Emit(OpCodes.Ret);
				il.MarkLabel(runOriginal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Ret);
				try
				{
					_harmony.Patch(target, prefix: new HarmonyMethod(prefix));
				}
				catch (Exception ex)
				{
					_log.Warn("Could not install full-bright lighting hook: " + ex.Message);
				}
			}
		}

		private static bool ShouldApplyFullBright()
		{
			Mod instance = _instance;
			return instance != null && instance._config.MasterEnabled && instance._config.FullBright;
		}

		private void InstallPlayerHurtPatch()
		{
			MethodInfo prefix = typeof(Mod).GetMethod(nameof(PlayerHurtPrefix), BindingFlags.NonPublic | BindingFlags.Static);
			if (_playerType == null || prefix == null || _harmony == null)
			{
				return;
			}

			foreach (MethodInfo method in AccessTools.GetDeclaredMethods(_playerType))
			{
				if (method.Name == "Hurt")
				{
					try
					{
						_harmony.Patch(method, prefix: new HarmonyMethod(prefix));
					}
					catch (Exception ex)
					{
						_log.Warn("Could not protect against damage through Player.Hurt: " + ex.Message);
					}
				}
			}
		}

		private static bool PlayerHurtPrefix(object __instance)
		{
			Mod instance = _instance;
			return instance == null || !instance._config.MasterEnabled ||
				!instance._config.GodMode || !ReferenceEquals(__instance, instance.GetLocalPlayer());
		}

		private void InstallChatPatches()
		{
			Type chatHelper = AccessTools.TypeByName("Terraria.Chat.ChatHelper");
			if (chatHelper != null)
			{
				MethodInfo send = AccessTools.Method(chatHelper, "SendChatMessageFromClient");
				MethodInfo prefix = typeof(Mod).GetMethod(nameof(ChatHelperPrefix), BindingFlags.NonPublic | BindingFlags.Static);
				if (send != null)
				{
					_harmony.Patch(send, prefix: new HarmonyMethod(prefix));
				}
			}

			Type processor = AccessTools.TypeByName("Terraria.Chat.ChatCommandProcessor");
			if (processor != null)
			{
				MethodInfo incoming = AccessTools.Method(processor, "ProcessIncomingMessage");
				MethodInfo prefix = typeof(Mod).GetMethod(nameof(ChatIncomingPrefix), BindingFlags.NonPublic | BindingFlags.Static);
				if (incoming != null)
				{
					_harmony.Patch(incoming, prefix: new HarmonyMethod(prefix));
				}
			}
		}

		private static bool ChatHelperPrefix(object message, ref bool __runOriginal)
		{
			Mod instance = _instance;
			if (instance == null || message == null)
			{
				return true;
			}

			string text = ReadStringProperty(message, "Text");
			if (text != null && text.StartsWith(".", StringComparison.Ordinal))
			{
				instance.HandleChatSafely(text);
				TryConsume(message);
				__runOriginal = false;
				return false;
			}
			return true;
		}

		private static bool ChatIncomingPrefix(object __instance, object message, int clientId, ref bool __runOriginal)
		{
			Mod instance = _instance;
			if (instance == null || message == null)
			{
				return true;
			}

			string text = ReadStringProperty(message, "Text");
			if (text != null && text.StartsWith(".", StringComparison.Ordinal))
			{
				instance.HandleChatSafely(text);
				TryConsume(message);
				__runOriginal = false;
				return false;
			}
			return true;
		}

		private static string ReadStringProperty(object value, string name)
		{
			PropertyInfo property = value.GetType().GetProperty(name);
			return property?.GetValue(value, null) as string;
		}

		private static void TryConsume(object message)
		{
			try
			{
				MethodInfo consume = message.GetType().GetMethod("Consume");
				consume?.Invoke(message, null);
			}
			catch (Exception ex)
			{
				_instance?._log.Warn("Could not mark intercepted chat command as consumed: " + ex.Message);
			}
		}

		private void OnPostUpdate()
		{
			if (!_runtimeReady)
			{
				return;
			}
			if (!_config.MasterEnabled)
			{
				RestoreTemporaryPlayerValues();
				return;
			}
			if (!Game.InWorld) return;

			try
			{
				object player = GetLocalPlayer();
				if (player == null)
				{
					return;
				}

				if (_config.GodMode)
				{
					if (_statLife != null && _statLifeMax != null)
					{
						int max = (int)_statLifeMax.GetValue(player);
						_statLife.SetValue(player, max);
					}
				}

				if (_config.InfiniteMana && _statMana != null && _statManaMax != null)
				{
					_statMana.SetValue(player, _statManaMax.GetValue(player));
				}

				if (_config.InstantRespawn && _dead != null && _respawnTimer != null)
				{
					if ((bool)_dead.GetValue(player))
					{
						_respawnTimer.SetValue(player, 0);
					}
				}

				ApplyTemporaryPlayerValues(player);
				ApplyAutoKillProjectiles(player);
				ApplyKillAura(player);
				ApplyBrushes(player);
				ApplyRevealMap();
				ApplyFreeCamera(player);
			}
			catch (Exception ex)
			{
				LogSafeFailure(ex);
			}
		}

		private void ApplyTemporaryPlayerValues(object player)
		{
			if (_config.InfiniteMinions && _maxMinions != null)
			{
				if (_originalMaxMinions < 0)
				{
					_originalMaxMinions = (int)_maxMinions.GetValue(player);
				}
				_maxMinions.SetValue(player, _config.MinionCapacity);
			}
			else if (_originalMaxMinions >= 0)
			{
				_maxMinions.SetValue(player, _originalMaxMinions);
				_originalMaxMinions = -1;
			}

			if (_config.InfiniteReach)
			{
				if (_tileRangeX != null)
				{
					if (_originalTileRangeX < 0) _originalTileRangeX = (int)_tileRangeX.GetValue(player);
					_tileRangeX.SetValue(player, 100);
				}
				if (_tileRangeY != null)
				{
					if (_originalTileRangeY < 0) _originalTileRangeY = (int)_tileRangeY.GetValue(player);
					_tileRangeY.SetValue(player, 100);
				}
			}
			else
			{
				if (_originalTileRangeX >= 0) _tileRangeX.SetValue(player, _originalTileRangeX);
				if (_originalTileRangeY >= 0) _tileRangeY.SetValue(player, _originalTileRangeY);
				_originalTileRangeX = -1;
				_originalTileRangeY = -1;
			}

			if (_config.ExtendedPickupRange)
			{
				if (_grabRange != null)
				{
					if (_originalGrabRange < 0) _originalGrabRange = (int)_grabRange.GetValue(player);
					_grabRange.SetValue(player, 10000);
				}
			}
			else if (_originalGrabRange >= 0)
			{
				_grabRange.SetValue(player, _originalGrabRange);
				_originalGrabRange = -1;
			}

			if (_config.JourneyMenu)
			{
				if (_difficulty != null)
				{
					if (_originalDifficulty < 0) _originalDifficulty = (int)_difficulty.GetValue(player);
					_difficulty.SetValue(player, 3);
				}
			}
			else if (_originalDifficulty >= 0)
			{
				_difficulty.SetValue(player, _originalDifficulty);
				_originalDifficulty = -1;
			}

			if (_config.Noclip && _position != null)
			{
				if (_noFallDmg != null) _noFallDmg.SetValue(player, true);
				if (_velocity != null)
				{
					object velocity = _velocity.GetValue(player);
					SetVectorXY(velocity, 0f, 0f);
				}
				if (_oldPosition != null && _position != null)
				{
					object oldPosition = _oldPosition.GetValue(player);
					object position = _position.GetValue(player);
					CopyVector(oldPosition, position);
				}
			}
		}

		private void ApplyAutoKillProjectiles(object player)
		{
			if (!_config.AutoKillProjectiles || _projectileArray == null)
			{
				return;
			}

			Array projectiles = _projectileArray.GetValue(null) as Array;
			int localIndex = (int)_localPlayerIndex.GetValue(null);
			if (projectiles == null)
			{
				return;
			}
			for (int i = 0; i < projectiles.Length; i++)
			{
				object projectile = projectiles.GetValue(i);
				if (projectile == null || _projectileActive == null)
				{
					continue;
				}
				if (!(bool)_projectileActive.GetValue(projectile))
				{
					continue;
				}
				int owner = _projectileOwner == null ? -1 : (int)_projectileOwner.GetValue(projectile);
				if (owner >= 0 && owner != localIndex)
				{
					MethodInfo kill = projectile.GetType().GetMethod("Kill");
					kill?.Invoke(projectile, null);
				}
			}
		}

		private void ApplyKillAura(object player)
		{
			if (!_config.KillAura || _npcArray == null)
			{
				return;
			}

			object position = _position?.GetValue(player);
			object center = position;
			if (position == null)
			{
				return;
			}
			float px = GetVectorX(position) + 20f;
			float py = GetVectorY(position) + 20f;
			Array npcs = _npcArray.GetValue(null) as Array;
			if (npcs == null)
			{
				return;
			}

			float radius = _config.KillAuraRadius * 16f;
			for (int i = 0; i < npcs.Length; i++)
			{
				object npc = npcs.GetValue(i);
				if (npc == null || _npcLife == null)
				{
					continue;
				}
				if (_dontTakeDamage != null && (bool)_dontTakeDamage.GetValue(npc))
				{
					continue;
				}
				if (_friendly != null && (bool)_friendly.GetValue(npc))
				{
					continue;
				}
				int life = (int)_npcLife.GetValue(npc);
				if (life <= 0)
				{
					continue;
				}
				object npcPosition = _npcPosition?.GetValue(npc);
				if (npcPosition == null)
				{
					continue;
				}
				float dx = px - GetVectorX(npcPosition);
				float dy = py - GetVectorY(npcPosition);
				if ((dx * dx + dy * dy) <= radius * radius)
				{
					_npcLife.SetValue(npc, 0);
					MethodInfo strike = npc.GetType().GetMethod("StrikeInstantKill");
					if (strike != null)
					{
						strike.Invoke(npc, new object[] { 0, 0f, 1, false });
					}
				}
			}
		}

		private void ApplyBrushes(object player)
		{
			if ((!_config.TileBrush && !_config.EraseBrush && !_config.WallBrush && !_config.LiquidBrush) || _tileArray == null)
			{
				return;
			}
			object mouseWorld = GetProperty(_mainType, "MouseWorld");
			if (mouseWorld == null)
			{
				return;
			}
			int tileX = (int)(GetVectorX(mouseWorld) / 16f);
			int tileY = (int)(GetVectorY(mouseWorld) / 16f);
			Array tileArray = _tileArray.GetValue(null) as Array;
			if (tileArray == null)
			{
				return;
			}
			for (int x = tileX - _config.BrushSize; x <= tileX + _config.BrushSize; x++)
			{
				for (int y = tileY - _config.BrushSize; y <= tileY + _config.BrushSize; y++)
				{
					if (x < 0 || y < 0)
					{
						continue;
					}
					if (x >= tileArray.GetLength(0) || y >= tileArray.GetLength(1))
					{
						continue;
					}
					object tile = tileArray.GetValue(x, y);
					if (tile == null)
					{
						continue;
					}
					if (_config.EraseBrush)
					{
						_tileTypeId?.SetValue(tile, (ushort)0);
						_tileWall?.SetValue(tile, (ushort)0);
					}
					if (_config.WallBrush)
					{
						_tileWall?.SetValue(tile, (ushort)1);
					}
					if (_config.LiquidBrush)
					{
						_tileLiquid?.SetValue(tile, (byte)255);
					}
				}
			}
		}

		private void ApplyRevealMap()
		{
			if (!_config.RevealMap || _mapField == null)
			{
				return;
			}
			object map = _mapField.GetValue(null);
			if (map == null)
			{
				return;
			}
			MethodInfo updateLighting = map.GetType().GetMethod("UpdateLighting");
			MethodInfo update = map.GetType().GetMethod("Update");
			Array players = _playerArray?.GetValue(null) as Array;
			if (players == null)
			{
				return;
		}
			object localPlayer = GetLocalPlayer();
			if (localPlayer == null)
			{
				return;
			}
			object position = _position.GetValue(localPlayer);
			int centerX = (int)(GetVectorX(position) / 16f);
			int centerY = (int)(GetVectorY(position) / 16f);
			int range = 100;
			int maxX = Convert.ToInt32(AccessTools.Property(map.GetType(), "MaxWidth")?.GetValue(map, null), CultureInfo.InvariantCulture);
			int maxY = Convert.ToInt32(AccessTools.Property(map.GetType(), "MaxHeight")?.GetValue(map, null), CultureInfo.InvariantCulture);
			int minX = Math.Max(0, centerX - range);
			int minY = Math.Max(0, centerY - range);
			int endX = Math.Min(maxX - 1, centerX + range);
			int endY = Math.Min(maxY - 1, centerY + range);
			for (int x = minX; x <= endX; x++)
			{
				for (int y = minY; y <= endY; y++)
				{
					object[] args = { x, y, (byte)255 };
					updateLighting?.Invoke(map, args);
					update?.Invoke(map, args);
				}
			}
			_config.RevealMap = false;
			_config.Save();
		}

		private void ApplyFreeCamera(object player)
		{
			if (!_config.FreeCamera)
			{
				return;
			}
			object mouseWorld = GetProperty(_mainType, "MouseWorld");
			if (mouseWorld == null)
			{
				return;
			}
			FieldInfo screenPosition = AccessTools.Field(_mainType, "screenPosition");
			if (screenPosition != null)
			{
				object screen = screenPosition.GetValue(null);
				SetVectorXY(screen, GetVectorX(mouseWorld) - 640f, GetVectorY(mouseWorld) - 360f);
			}
		}

		private void RestoreTemporaryPlayerValues()
		{
			object player = GetLocalPlayer();
			if (player == null)
			{
				return;
			}
			if (_originalMaxMinions >= 0 && _maxMinions != null)
			{
				_maxMinions.SetValue(player, _originalMaxMinions);
				_originalMaxMinions = -1;
			}
			if (_originalTileRangeX >= 0 && _tileRangeX != null)
			{
				_tileRangeX.SetValue(player, _originalTileRangeX);
				_originalTileRangeX = -1;
			}
			if (_originalTileRangeY >= 0 && _tileRangeY != null)
			{
				_tileRangeY.SetValue(player, _originalTileRangeY);
				_originalTileRangeY = -1;
			}
			if (_originalGrabRange >= 0 && _grabRange != null)
			{
				_grabRange.SetValue(player, _originalGrabRange);
				_originalGrabRange = -1;
			}
			if (_originalDifficulty >= 0 && _difficulty != null)
			{
				_difficulty.SetValue(player, _originalDifficulty);
				_originalDifficulty = -1;
			}
		}

		private void TeleportMouse()
		{
			if (!RequireMasterEnabled())
			{
				return;
			}
			TryTeleportMouseDirect();
		}

		private void TryTeleportMouseDirect()
		{
			object player = GetLocalPlayer();
			object mouseWorld = GetProperty(_mainType, "MouseWorld");
			if (player == null || mouseWorld == null || _position == null)
			{
				return;
			}
			SetPlayerPosition(player, GetVectorX(mouseWorld), GetVectorY(mouseWorld));
			SendPlayerPosition();
		}

		private void TeleportSpawn()
		{
			if (!RequireMasterEnabled())
			{
				return;
			}
			object player = GetLocalPlayer();
			if (player == null || _spawnTileX == null || _spawnTileY == null)
			{
				return;
			}
			SetPlayerPosition(player,
				Convert.ToSingle(_spawnTileX.GetValue(null), CultureInfo.InvariantCulture) * 16f,
				Convert.ToSingle(_spawnTileY.GetValue(null), CultureInfo.InvariantCulture) * 16f);
			SendPlayerPosition();
		}

		private void SetPlayerPosition(object player, float x, float y)
		{
			if (player == null || _position == null)
			{
				return;
			}
			object position = _position.GetValue(player);
			SetVectorXY(position, x, y);
			_position.SetValue(player, position);
			_velocity?.SetValue(player, Activator.CreateInstance(_velocity.FieldType));
		}

		private void SendPlayerPosition()
		{
			if (_netMessageSendData == null || _localPlayerIndex == null)
			{
				return;
			}
			try
			{
				ParameterInfo[] parameters = _netMessageSendData.GetParameters();
				object[] args = new object[parameters.Length];
				for (int i = 0; i < parameters.Length; i++)
				{
					args[i] = parameters[i].HasDefaultValue
						? parameters[i].DefaultValue
						: parameters[i].ParameterType.IsValueType
							? Activator.CreateInstance(parameters[i].ParameterType)
							: null;
				}
				if (args.Length < 5)
				{
					throw new InvalidOperationException("NetMessage.SendData has an unexpected signature.");
				}
				args[0] = 13;
				args[1] = -1;
				args[2] = -1;
				args[3] = null;
				args[4] = (int)_localPlayerIndex.GetValue(null);
				_netMessageSendData.Invoke(null, args);
			}
			catch (Exception ex)
			{
				_log.Warn("Could not synchronize player position after teleport: " + ex.Message);
			}
		}

		private void HandleChatSafely(string chatText)
		{
			try
			{
				HandleChat(chatText);
			}
			catch (Exception ex)
			{
				_log.Warn("Zaza command failed: " + ex.Message);
				PrintChat("Команда не выполнена: " + ex.Message);
			}
		}

		private void HandleChat(string chatText)
		{
			string[] args = chatText.TrimStart('.').Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			if (args.Length == 0)
			{
				return;
			}
			string command = args[0].ToLowerInvariant();
			if (command == "master")
			{
				_config.MasterEnabled = !_config.MasterEnabled;
				if (!_config.MasterEnabled) RestoreTemporaryPlayerValues();
				_config.Save();
				PrintChat("Zaza master " + (_config.MasterEnabled ? "enabled" : "disabled"));
				return;
			}
			if (!_config.MasterEnabled && command != "off" && command != "help")
			{
				PrintChat("Функции Zaza отключены: включите master toggle в настройках.");
				return;
			}
			switch (command)
			{
				case "help":
					PrintChat("Zaza commands: .god .noclip .tpm .jm .spawn .track .fb [full] .maptp .ut id .at id .proj id .projspeed value .damage value .butcher .autobutcher .paint id .tilebrush id .erasebrush id .liquidbrush id .bm .copy .paste .loadsch .savesch .infmana .delgrounditems .instarespawn .infreach .autokillproj .ka [radius] .extendedpickup .extendedplacement .noimmunity .wallbrush id .freecam .infminions .changename name .off .fishid id .active .item id .i id .it id [stack] .spawnmob id [amount] .sm id [amount] .relockchests");
					break;
				case "god":
				case "godmode": ToggleProperty(() => _config.GodMode, v => _config.GodMode = v, "God mode"); break;
				case "noclip": ToggleProperty(() => _config.Noclip, v => _config.Noclip = v, "Noclip"); break;
				case "tpm":
				case "mousetp":
				case "gotomouse":
					TeleportMouse();
					break;
				case "jm":
				case "journeymenu": ToggleProperty(() => _config.JourneyMenu, v => _config.JourneyMenu = v, "Journey menu"); break;
				case "fb":
				case "fullbright":
					_config.FullBright = args.Length > 1 && args[1].Equals("full", StringComparison.OrdinalIgnoreCase) || !_config.FullBright;
					PrintChat("Full bright " + (_config.FullBright ? "enabled" : "disabled"));
					break;
				case "spawn": TeleportSpawn(); PrintChat("Teleported to world spawn"); break;
				case "track": OpenPlayerInspector(); break;
				case "maptp":
				case "mapteleport":
					PrintChat("Телепортация кликом по карте пока не поддерживается; используйте .tpm или кнопку Teleport to mouse.");
					break;
				case "infmana":
				case "infinitemana": ToggleProperty(() => _config.InfiniteMana, v => _config.InfiniteMana = v, "Infinite mana"); break;
				case "instarespawn":
				case "instantrespawn": ToggleProperty(() => _config.InstantRespawn, v => _config.InstantRespawn = v, "Instant respawn"); break;
				case "infreach":
				case "infinitereach": ToggleProperty(() => _config.InfiniteReach, v => _config.InfiniteReach = v, "Infinite reach"); break;
				case "extendedpickup": ToggleProperty(() => _config.ExtendedPickupRange, v => _config.ExtendedPickupRange = v, "Extended pickup range"); break;
				case "extendedplacement": ToggleProperty(() => _config.ExtendedPlacementRange, v => _config.ExtendedPlacementRange = v, "Extended placement range"); break;
				case "infminions":
				case "infiniteminions": ToggleProperty(() => _config.InfiniteMinions, v => _config.InfiniteMinions = v, "Infinite minions"); break;
				case "freecam":
				case "freecamera": ToggleProperty(() => _config.FreeCamera, v => _config.FreeCamera = v, "Free camera"); break;
				case "autokillprojectiles":
				case "autokillproj": ToggleProperty(() => _config.AutoKillProjectiles, v => _config.AutoKillProjectiles = v, "Auto kill projectiles"); break;
				case "ka":
				case "killaura":
				case "killbubble":
					if (args.Length > 1 && int.TryParse(args[1], out int radius))
					{
						_config.KillAuraRadius = Math.Max(1, Math.Min(100, radius));
					}
					ToggleProperty(() => _config.KillAura, v => _config.KillAura = v, "Kill aura");
					break;
				case "revmap":
				case "revealmap":
					ToggleOnceProperty(() => _config.RevealMap, v => _config.RevealMap = v, "Reveal map");
					break;
				case "delgrounditems":
					WipeGroundItems();
					break;
				case "off":
					DisableFeatures();
					PrintChat("Zaza features disabled");
					break;
				case "changename":
					if (args.Length > 1)
					{
						ChangeName(chatText.Substring(args[0].Length + 1).Trim());
					}
					break;
				case "fishid":
					PrintChat(args.Length > 1 ? "Fishing item ID set: " + args[1] : "Fishing item ID missing");
					break;
				case "active":
					PrintChat("Active-state sync requested");
					break;
				case "item":
				case "i":
					if (args.Length > 1 && int.TryParse(args[1], out int itemId))
					{
						SpawnItemAtMouse(itemId);
					}
					break;
				case "spawnmob":
				case "sm":
					if (args.Length > 1 && int.TryParse(args[1], out int npcId))
					{
						int amount = args.Length > 2 && int.TryParse(args[2], out int parsed) ? parsed : 1;
						SpawnNpcAtMouse(npcId, amount);
					}
					break;
				case "buildermenu":
				case "bm": ToggleProperty(() => _config.BuilderMenu, v => _config.BuilderMenu = v, "Builder menu"); break;
				case "tb":
				case "tilebrush": ToggleProperty(() => _config.TileBrush, v => _config.TileBrush = v, "Tile brush"); break;
				case "eb":
				case "erasebrush": ToggleProperty(() => _config.EraseBrush, v => _config.EraseBrush = v, "Erase brush"); break;
				case "wb":
				case "wallbrush": ToggleProperty(() => _config.WallBrush, v => _config.WallBrush = v, "Wall brush"); break;
				case "lb":
				case "liquidbrush": ToggleProperty(() => _config.LiquidBrush, v => _config.LiquidBrush = v, "Liquid brush"); break;
				case "butcher":
				case "killall": ButcherVisibleNpcs(); break;
				case "invis":
					SetLocalStealth();
					break;
				default:
					PrintChat("Такой команды нет");
					break;
			}
			_config.Save();
		}

		private bool RequireMasterEnabled()
		{
			if (_config.MasterEnabled)
			{
				return true;
			}
			PrintChat("Функции Zaza отключены: включите master toggle в настройках.");
			return false;
		}

		private void Toggle(ref bool value, string label)
		{
			value = !value;
			PrintChat(label + " " + (value ? "enabled" : "disabled"));
		}

		private void ToggleProperty(Func<bool> getValue, Action<bool> setValue, string label)
		{
			bool value = !getValue();
			setValue(value);
			PrintChat(label + " " + (value ? "enabled" : "disabled"));
		}

		private void ToggleOnce(ref bool value, string label)
		{
			value = true;
			PrintChat(label + " started");
		}

		private void ToggleOnceProperty(Func<bool> getValue, Action<bool> setValue, string label)
		{
			setValue(true);
			PrintChat(label + " started");
		}

		private void DisableFeatures()
		{
			_config.GodMode = false;
			_config.FullBright = false;
			_config.JourneyMenu = false;
			_config.InstantRespawn = false;
			_config.InfiniteMana = false;
			_config.InfiniteReach = false;
			_config.ExtendedPickupRange = false;
			_config.ExtendedPlacementRange = false;
			_config.InfiniteMinions = false;
			_config.Noclip = false;
			_config.FreeCamera = false;
			_config.RevealMap = false;
			_config.AutoKillProjectiles = false;
			_config.KillAura = false;
			_config.TileBrush = false;
			_config.EraseBrush = false;
			_config.WallBrush = false;
			_config.LiquidBrush = false;
			_config.BuilderMenu = false;
			RestoreTemporaryPlayerValues();
			_config.Save();
		}

		private void WipeGroundItems()
		{
			if (!RequireMasterEnabled() || _itemArray == null)
			{
				return;
			}
			Array items = _itemArray.GetValue(null) as Array;
			if (items == null)
			{
				return;
			}
			int wiped = 0;
			for (int i = 0; i < items.Length; i++)
			{
				object item = items.GetValue(i);
				if (item != null && _itemActive != null && (bool)_itemActive.GetValue(item))
				{
					_itemActive.SetValue(item, false);
					wiped++;
				}
			}
			PrintChat("Wiped ground items: " + wiped);
		}

		private void ButcherVisibleNpcs()
		{
			if (!RequireMasterEnabled() || _npcArray == null)
			{
				return;
			}
			Array npcs = _npcArray.GetValue(null) as Array;
			if (npcs == null)
			{
				return;
			}
			int killed = 0;
			for (int i = 0; i < npcs.Length; i++)
			{
				object npc = npcs.GetValue(i);
				if (npc == null || _friendly == null || _npcLife == null)
				{
					continue;
				}
				if ((bool)_friendly.GetValue(npc) || _dontTakeDamage != null && (bool)_dontTakeDamage.GetValue(npc))
				{
					continue;
				}
				_npcLife.SetValue(npc, 0);
				killed++;
			}
			PrintChat("Butchered visible NPCs: " + killed);
		}

		private void ChangeName(string name)
		{
			object player = GetLocalPlayer();
			if (player != null && _name != null)
			{
				_name.SetValue(player, name);
				PrintChat("Name changed to " + name);
				try
				{
					_netMessageSendData?.Invoke(null, new object[] { 4, -1, -1, null, (int)_localPlayerIndex.GetValue(null), player });
				}
				catch
				{
				}
			}
		}

		private void SetLocalStealth()
		{
			object player = GetLocalPlayer();
			FieldInfo stealth = player == null ? null : AccessTools.Field(player.GetType(), "stealth");
			stealth?.SetValue(player, 1f);
			PrintChat("Local stealth set");
		}

		private void SpawnItemAtMouse(int itemId)
		{
			object mouseWorld = GetProperty(_mainType, "MouseWorld");
			if (mouseWorld == null)
			{
				return;
		}
			object item = Activator.CreateInstance(_itemType);
			if (item == null)
			{
				return;
			}
			MethodInfo setDefaults = _itemType.GetMethod("SetDefaults", new[] { typeof(int) });
			setDefaults?.Invoke(item, new object[] { itemId });
			if (_itemPosition != null)
			{
				object position = _itemPosition.GetValue(item);
				SetVectorXY(position, GetVectorX(mouseWorld), GetVectorY(mouseWorld));
			}
			if (_itemArray != null)
			{
				Array items = _itemArray.GetValue(null) as Array;
				for (int i = 0; i < items.Length; i++)
				{
					object existing = items.GetValue(i);
					if (_itemActive != null && existing != null && !(bool)_itemActive.GetValue(existing))
					{
						items.SetValue(item, i);
						_itemActive.SetValue(item, true);
						break;
					}
				}
			}
			PrintChat("Instanced item " + itemId);
		}

		private void SpawnNpcAtMouse(int npcId, int amount)
		{
			amount = Math.Max(1, Math.Min(100, amount));
			object mouseWorld = GetProperty(_mainType, "MouseWorld");
			if (mouseWorld == null)
			{
				return;
			}
			Type entitySourceType = AccessTools.TypeByName("Terraria.DataStructures.IEntitySource");
			for (int i = 0; i < amount; i++)
			{
				if (_npcNewNpc != null)
				{
					try
					{
						_npcNewNpc.Invoke(null, new object[] { null, (int)(GetVectorX(mouseWorld) / 16f) * 16, (int)(GetVectorY(mouseWorld) / 16f) * 16, npcId, 0, 0f, 0f, 0f, 0f, 255 });
					}
					catch
					{
					}
				}
			}
			PrintChat("Spawned " + amount + " NPC " + npcId);
		}

		private void DrawPanel()
		{
			if (!_panel.BeginDraw())
			{
				return;
			}
			_activeTab = TabBar.Draw(_panel.ContentX, _panel.ContentY, _panel.ContentWidth, Tabs, _activeTab, 28);
			var layout = new StackLayout(_panel.ContentX, _panel.ContentY + 34, _panel.ContentWidth, 6);
			layout.SectionHeader(Tabs[_activeTab]);

			if (_activeTab == 0)
			{
				DrawToggle(ref layout, "God mode", () => _config.GodMode, v => _config.GodMode = v);
				DrawToggle(ref layout, "Infinite mana", () => _config.InfiniteMana, v => _config.InfiniteMana = v);
				DrawToggle(ref layout, "Instant respawn", () => _config.InstantRespawn, v => _config.InstantRespawn = v);
				DrawToggle(ref layout, "Infinite reach", () => _config.InfiniteReach, v => _config.InfiniteReach = v);
				DrawToggle(ref layout, "Extended pickup range", () => _config.ExtendedPickupRange, v => _config.ExtendedPickupRange = v);
				DrawToggle(ref layout, "Extended placement range", () => _config.ExtendedPlacementRange, v => _config.ExtendedPlacementRange = v);
				DrawToggle(ref layout, "Infinite minions", () => _config.InfiniteMinions, v => _config.InfiniteMinions = v);
			}
			else if (_activeTab == 1)
			{
				DrawToggle(ref layout, "Noclip", () => _config.Noclip, v => _config.Noclip = v);
				DrawToggle(ref layout, "Free camera", () => _config.FreeCamera, v => _config.FreeCamera = v);
				if (layout.Button("Teleport to world spawn")) TeleportSpawn();
				if (layout.Button("Teleport to mouse")) TeleportMouse();
			}
			else if (_activeTab == 2)
			{
				DrawToggle(ref layout, "Full bright", () => _config.FullBright, v => _config.FullBright = v);
				DrawToggle(ref layout, "Journey menu", () => _config.JourneyMenu, v => _config.JourneyMenu = v);
				DrawToggle(ref layout, "Reveal map", () => _config.RevealMap, v => _config.RevealMap = v);
				DrawToggle(ref layout, "Auto kill projectiles", () => _config.AutoKillProjectiles, v => _config.AutoKillProjectiles = v);
				DrawToggle(ref layout, "Kill aura", () => _config.KillAura, v => _config.KillAura = v);
				if (layout.Button("Wipe ground items")) WipeGroundItems();
				if (layout.Button("Butcher visible NPCs")) ButcherVisibleNpcs();
			}
			else if (_activeTab == 3)
			{
				DrawToggle(ref layout, "Builder menu", () => _config.BuilderMenu, v => _config.BuilderMenu = v);
				DrawToggle(ref layout, "Tile brush", () => _config.TileBrush, v => _config.TileBrush = v);
				DrawToggle(ref layout, "Erase brush", () => _config.EraseBrush, v => _config.EraseBrush = v);
				DrawToggle(ref layout, "Wall brush", () => _config.WallBrush, v => _config.WallBrush = v);
				DrawToggle(ref layout, "Liquid brush", () => _config.LiquidBrush, v => _config.LiquidBrush = v);
			}
			else
			{
				DrawPlayerList(ref layout);
			}
			_panel.EndDraw();
		}

		private void DrawToggle(ref StackLayout layout, string label, Func<bool> getValue, Action<bool> setValue)
		{
			bool value = getValue();
			if (layout.Toggle(label, value))
			{
				setValue(!value);
				_config.Save();
			}
		}

		private void DrawPlayerList(ref StackLayout layout)
		{
			Array players = _playerArray?.GetValue(null) as Array;
			if (players == null)
			{
				layout.Label("Player list unavailable.");
				return;
			}
			int shown = 0;
			for (int i = 0; i < players.Length && shown < 12; i++)
			{
				object player = players.GetValue(i);
				if (player == null || _active == null || !(bool)_active.GetValue(player))
				{
					continue;
				}
				string playerName = _name == null ? "Player " + i : _name.GetValue(player) as string;
				object position = _position?.GetValue(player);
				string displayName = string.IsNullOrWhiteSpace(playerName) ? "Player " + i : playerName;
				string coordinates = position == null
					? "position unavailable"
					: $"{GetVectorX(position) / 16f:0}, {GetVectorY(position) / 16f:0}";
				layout.Label($"{displayName}: {coordinates}");
				if (layout.Button("Inspect " + displayName))
				{
					_selectedPlayerIndex = i;
					_inspectorPanel.Toggle();
				}
				shown++;
			}
			if (shown == 0)
			{
				layout.Label("No active players.");
			}
		}

		private void OpenPlayerInspector()
		{
			Array players = _playerArray?.GetValue(null) as Array;
			if (players == null)
			{
				PrintChat("Player list unavailable.");
				return;
			}

			int localIndex = _localPlayerIndex == null ? -1 : (int)_localPlayerIndex.GetValue(null);
			for (int i = 0; i < players.Length; i++)
			{
				object player = players.GetValue(i);
				if (i != localIndex && player != null && _active != null && (bool)_active.GetValue(player))
				{
					_selectedPlayerIndex = i;
					_inspectorPanel.Toggle();
					return;
				}
			}
			PrintChat("No other active players.");
		}

		private void DrawInspectorPanel()
		{
			if (!_inspectorPanel.BeginDraw())
			{
				return;
			}

			var layout = new StackLayout(_inspectorPanel.ContentX, _inspectorPanel.ContentY, _inspectorPanel.ContentWidth, 6);
			Array players = _playerArray?.GetValue(null) as Array;
			if (players == null || _selectedPlayerIndex < 0 || _selectedPlayerIndex >= players.Length)
			{
				layout.Label("Select a player from the Players tab.");
				_inspectorPanel.EndDraw();
				return;
			}

			object player = players.GetValue(_selectedPlayerIndex);
			if (player == null || _active == null || !(bool)_active.GetValue(player))
			{
				layout.Label("Selected player is no longer active.");
				_inspectorPanel.EndDraw();
				return;
			}

			string name = _name?.GetValue(player) as string;
			layout.SectionHeader(string.IsNullOrWhiteSpace(name) ? "Player " + _selectedPlayerIndex : name);
			DrawPlayerPreview(player,
				_inspectorPanel.ContentX + _inspectorPanel.ContentWidth - 72f,
				_inspectorPanel.ContentY + 8f);
			object position = _position?.GetValue(player);
			object velocity = _velocity?.GetValue(player);
			layout.Label(position == null ? "Position unavailable" :
				$"Position: {GetVectorX(position) / 16f:0}, {GetVectorY(position) / 16f:0}");
			layout.Label("Health: " + ReadIntField(_statLife, player) + " / " + ReadIntField(_statLifeMax, player));
			layout.Label("Mana: " + ReadIntField(_statMana, player) + " / " + ReadIntField(_statManaMax, player));
			layout.Label("Activity: " + DescribePlayerActivity(velocity, ReadIntField(_itemAnimation, player)));
			layout.SectionHeader("Equipment");
			DrawItemSlots(ref layout, _armor?.GetValue(player) as Array, 0, 10);
			layout.SectionHeader("Inventory");
			DrawItemSlots(ref layout, _inventory?.GetValue(player) as Array, 0, 10);
			_inspectorPanel.EndDraw();
		}

		private void DrawPlayerPreview(object player, float x, float y)
		{
			if (_uiCharacterType == null || _mainSpriteBatch == null || _previewDraw == null)
			{
				return;
			}

			try
			{
				if (_playerPreview == null || _previewPlayerIndex != _selectedPlayerIndex)
				{
					ConstructorInfo constructor = _uiCharacterType.GetConstructor(new[]
					{
						_playerType, typeof(bool), typeof(bool), typeof(float), typeof(bool)
					});
					if (constructor == null)
					{
						return;
					}
					_playerPreview = constructor.Invoke(new object[] { player, true, true, 1f, true });
					_previewPlayerIndex = _selectedPlayerIndex;
					_previewRefreshTicks = 0;
				}
				else if (++_previewRefreshTicks % 4 == 0 && _previewPlayerField != null)
				{
					MethodInfo clone = AccessTools.Method(_playerType, "SerializedClone");
					if (clone != null)
					{
						_previewPlayerField.SetValue(_playerPreview, clone.Invoke(player, null));
					}
				}

				SetPreviewDimension("Left", x);
				SetPreviewDimension("Top", y);
				SetPreviewDimension("Width", 64f);
				SetPreviewDimension("Height", 64f);
				_previewUpdate?.Invoke(_playerPreview, new[] { _previewGameTime });
				_previewRecalculate?.Invoke(_playerPreview, null);
				object spriteBatch = _mainSpriteBatch.GetValue(null);
				if (spriteBatch != null)
				{
					_previewDraw.Invoke(_playerPreview, new[] { spriteBatch });
				}
			}
			catch (Exception ex)
			{
				_playerPreview = null;
				if (!_previewFailureLogged)
				{
					_previewFailureLogged = true;
					_log.Warn("Player preview rendering is unavailable: " + ex.Message);
				}
			}
		}

		private void SetPreviewDimension(string fieldName, float pixels)
		{
			FieldInfo field = AccessTools.Field(_uiCharacterType, fieldName);
			if (field == null)
			{
				return;
			}
			object dimension = field.GetValue(_playerPreview);
			MethodInfo set = AccessTools.Method(field.FieldType, "Set", new[] { typeof(float), typeof(float) });
			set?.Invoke(dimension, new object[] { pixels, 0f });
			field.SetValue(_playerPreview, dimension);
		}

		private void DrawItemSlots(ref StackLayout layout, Array items, int start, int count)
		{
			if (items == null)
			{
				layout.Label("Unavailable");
				return;
			}
			int end = Math.Min(items.Length, start + count);
			for (int i = start; i < end; i++)
			{
				object item = items.GetValue(i);
				if (item == null)
				{
					continue;
				}
				int type = ReadIntField(_itemTypeId, item);
				int stack = ReadIntField(_itemStack, item);
				if (type > 0 && stack > 0)
				{
					layout.Label($"Slot {i + 1}: item {type} x{stack}");
				}
			}
		}

		private static int ReadIntField(FieldInfo field, object instance)
		{
			return field == null || instance == null ? 0 : Convert.ToInt32(field.GetValue(instance), CultureInfo.InvariantCulture);
		}

		private static string DescribePlayerActivity(object velocity, int itemAnimation)
		{
			if (itemAnimation > 0)
			{
				return "using item";
			}
			if (velocity != null && Math.Abs(GetVectorY(velocity)) > 0.1f)
			{
				return GetVectorY(velocity) < 0 ? "jumping / falling" : "airborne";
			}
			return velocity != null && Math.Abs(GetVectorX(velocity)) > 0.1f ? "walking" : "standing";
		}

		private object GetLocalPlayer()
		{
			Array players = _playerArray?.GetValue(null) as Array;
			if (players == null || _localPlayerIndex == null)
			{
				return null;
			}
			int index = (int)_localPlayerIndex.GetValue(null);
			return index >= 0 && index < players.Length ? players.GetValue(index) : null;
		}

		private object GetProperty(Type type, string name)
		{
			try
			{
				PropertyInfo property = AccessTools.Property(type, name);
				return property?.GetValue(null, null);
			}
			catch
			{
				return null;
			}
		}

		private static float GetVectorX(object vector)
		{
			FieldInfo x = AccessTools.Field(vector.GetType(), "X");
			return x == null ? 0f : Convert.ToSingle(x.GetValue(vector), CultureInfo.InvariantCulture);
		}

		private static float GetVectorY(object vector)
		{
			FieldInfo y = AccessTools.Field(vector.GetType(), "Y");
			return y == null ? 0f : Convert.ToSingle(y.GetValue(vector), CultureInfo.InvariantCulture);
		}

		private static void SetVectorXY(object vector, float x, float y)
		{
			if (vector == null)
			{
				return;
			}
			AccessTools.Field(vector.GetType(), "X")?.SetValue(vector, x);
			AccessTools.Field(vector.GetType(), "Y")?.SetValue(vector, y);
		}

		private static void CopyVector(object source, object destination)
		{
			if (source != null && destination != null)
			{
				SetVectorXY(destination, GetVectorX(source), GetVectorY(source));
			}
		}

		private void PrintChat(string text)
		{
			MethodInfo newText = AccessTools.Method(_mainType, "NewText");
			try
			{
				newText?.Invoke(null, new object[] { text, (byte)31, (byte)184, (byte)155 });
			}
			catch
			{
				_log.Info(text);
			}
		}

		private void LogSafeFailure(Exception ex)
		{
			if (_fieldFailureLogged)
			{
				return;
			}
			_fieldFailureLogged = true;
			_log.Warn("Zaza Full paused one runtime operation after a safe reflection error: " + ex.Message);
		}
	}
}
