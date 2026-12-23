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
		private static readonly TimeSpan RepeatInterval = TimeSpan.FromSeconds(10);
		private static Mod _instance;

		private readonly object _sync = new object();
		private readonly Dictionary<string, DateTime> _lastAlertByKey =
			new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
		private readonly List<string> _recentEntries = new List<string>();
		private readonly DraggablePanel _panel =
			new DraggablePanel("zaza-watch", "Zaza Watch", 430, 360);

		private ILogger _log;
		private Config _config;
		private Harmony _harmony;
		private DateTime _lastScanUtc;
		private int _activeTab;
		private bool _runtimeFieldsValidated;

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
		}

		public void OnWorldUnload()
		{
			_lastScanUtc = DateTime.MinValue;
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
			if (mainType == null
				|| AccessTools.Field(mainType, "player") == null
				|| AccessTools.Field(mainType, "projectile") == null)
			{
				_log.Warn("Zaza Watch could not resolve player/projectile arrays; minion monitoring is unavailable.");
				return;
			}

			_runtimeFieldsValidated = true;
		}

		private void OnPostUpdate()
		{
			if (!_config.Enabled
				|| !_runtimeFieldsValidated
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
			ScanRemoteMinionCounts();
		}

		private void ScanRemoteMinionCounts()
		{
			Type mainType = AccessTools.TypeByName("Terraria.Main");
			Array players = AccessTools.Field(mainType, "player").GetValue(null) as Array;
			Array projectiles = AccessTools.Field(mainType, "projectile").GetValue(null) as Array;
			FieldInfo localPlayerField = AccessTools.Field(mainType, "myPlayer");

			if (players == null || projectiles == null || localPlayerField == null)
			{
				_log.Warn("Zaza Watch could not read current player/projectile state; minion monitoring paused.");
				_runtimeFieldsValidated = false;
				return;
			}

			int localPlayer = (int)localPlayerField.GetValue(null);
			for (int playerIndex = 0; playerIndex < players.Length; playerIndex++)
			{
				if (playerIndex == localPlayer)
				{
					continue;
				}

				object player = players.GetValue(playerIndex);
				if (!TryReadField(player, "active", out bool active)
					|| !active
					|| !TryReadField(player, "maxMinions", out float maxMinions))
				{
					continue;
				}

				float observedSlots = 0f;
				for (int projectileIndex = 0; projectileIndex < projectiles.Length; projectileIndex++)
				{
					object projectile = projectiles.GetValue(projectileIndex);
					if (!TryReadField(projectile, "active", out bool projectileActive)
						|| !projectileActive
						|| !TryReadField(projectile, "owner", out int owner)
						|| owner != playerIndex
						|| !TryReadField(projectile, "minionSlots", out float minionSlots))
					{
						continue;
					}

					if (minionSlots > 0f)
					{
						observedSlots += minionSlots;
					}
				}

				float allowedSlots = maxMinions + _config.MinionSlotAllowance;
				if (observedSlots > allowedSlots)
				{
					string playerName = TryReadField(player, "name", out string name) && !string.IsNullOrWhiteSpace(name)
						? name
						: $"Player {playerIndex}";
					RecordObservation(
						$"minions:{playerIndex}",
						"Suspicious minion capacity",
						$"{playerName}: observed {observedSlots:0.##} slots; reported capacity {maxMinions:0.##} + allowance {_config.MinionSlotAllowance}");
				}
			}
		}

		private static void HurtPrefix(object __instance, object[] __args, MethodBase __originalMethod, ref int __state)
		{
			__state = -1;
			Mod instance = _instance;
			if (instance == null || !instance._config.Enabled || !Game.IsClient)
			{
				return;
			}

			int pvpIndex = FindParameterIndex(__originalMethod, "pvp");
			if (pvpIndex < 0 || __args[pvpIndex] is not bool isPvp || !isPvp)
			{
				return;
			}

			if (TryReadField(__instance, "statLife", out int life))
			{
				__state = life;
			}
		}

		private static void HurtPostfix(object __instance, object[] __args, MethodBase __originalMethod, int __state)
		{
			Mod instance = _instance;
			if (instance == null || __state < 0 || !instance._config.Enabled)
			{
				return;
			}

			int pvpIndex = FindParameterIndex(__originalMethod, "pvp");
			if (pvpIndex < 0 || __args[pvpIndex] is not bool isPvp || !isPvp
				|| !TryReadField(__instance, "statLife", out int lifeAfter))
			{
				return;
			}

			int actualDamage = Math.Max(0, __state - lifeAfter);
			if (actualDamage < instance._config.DamageThreshold)
			{
				return;
			}

			int damageSourceIndex = FindParameterIndex(__originalMethod, "damageSource");
			object damageSource = damageSourceIndex >= 0 ? __args[damageSourceIndex] : null;
			int attackerIndex = TryReadField(damageSource, "_sourcePlayerIndex", out int sourcePlayerIndex)
				? sourcePlayerIndex
				: -1;
			string attackerName = GetPlayerName(attackerIndex);
			string victimName = TryReadField(__instance, "name", out string name) && !string.IsNullOrWhiteSpace(name)
				? name
				: "local player";

			int critIndex = FindParameterIndex(__originalMethod, "Crit");
			bool critical = critIndex >= 0 && __args[critIndex] is bool crit && crit;
			instance.RecordObservation(
				$"damage:{attackerIndex}",
				"High PvP damage",
				$"{attackerName} dealt {actualDamage} actual damage to {victimName}{(critical ? " (critical)" : "")}");
		}

		private static string GetPlayerName(int playerIndex)
		{
			Type mainType = AccessTools.TypeByName("Terraria.Main");
			Array players = mainType == null ? null : AccessTools.Field(mainType, "player")?.GetValue(null) as Array;
			if (players != null && playerIndex >= 0 && playerIndex < players.Length)
			{
				object player = players.GetValue(playerIndex);
				if (TryReadField(player, "name", out string name) && !string.IsNullOrWhiteSpace(name))
				{
					return name;
				}
			}

			return playerIndex >= 0 ? $"Player {playerIndex}" : "Unknown player";
		}

		private void RecordObservation(string key, string category, string details)
		{
			DateTime now = DateTime.UtcNow;
			string entry;
			lock (_sync)
			{
				if (_lastAlertByKey.TryGetValue(key, out DateTime lastAlert)
					&& now - lastAlert < RepeatInterval)
				{
					return;
				}

				_lastAlertByKey[key] = now;
				entry = $"[{now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} UTC] {category}: {details}";
				_recentEntries.Insert(0, entry);
				if (_recentEntries.Count > 100)
				{
					_recentEntries.RemoveAt(_recentEntries.Count - 1);
				}
			}

			_log.Warn(entry);
			try
			{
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
				_log.Warn($"Zaza Watch could not append its journal: {ex.Message}");
			}
			catch (UnauthorizedAccessException ex)
			{
				_log.Warn($"Zaza Watch could not append its journal: {ex.Message}");
			}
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
				layout.Label("High PvP damage is measured on this client when you are hit.");
				layout.Label("Observations are hints, not proof of cheating.");
				if (layout.Toggle("Enable monitoring", _config.Enabled))
				{
					_config.Enabled = !_config.Enabled;
					_config.Save();
				}
				layout.Label($"Damage alert threshold: {_config.DamageThreshold}");
				layout.Label($"Minion slot allowance: +{_config.MinionSlotAllowance}");
				layout.Label("Repeated alerts are limited to one per player per 10 seconds.");
			}
			else
			{
				layout.SectionHeader("Recent observations");
				if (layout.Button("Clear visible journal"))
				{
					lock (_sync)
					{
						_recentEntries.Clear();
					}
				}

				lock (_sync)
				{
					int shown = Math.Min(8, _recentEntries.Count);
					for (int i = 0; i < shown; i++)
					{
						layout.Label(_recentEntries[i]);
					}
					if (shown == 0)
					{
						layout.Label("No observations yet.");
					}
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

		private static bool TryReadField<T>(object instance, string fieldName, out T value)
		{
			value = default(T);
			if (instance == null)
			{
				return false;
			}

			FieldInfo field = AccessTools.Field(instance.GetType(), fieldName);
			if (field == null || !(field.GetValue(instance) is T fieldValue))
			{
				return false;
			}

			value = fieldValue;
			return true;
		}
	}
}
