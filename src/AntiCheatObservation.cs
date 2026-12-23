using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Terraria.Zaza;

public sealed class AntiCheatObservation
{
	public const int DefaultDamageThreshold = 2000;
	public const int MinionBonusAllowance = 2;
	public static readonly TimeSpan NotificationCooldown = TimeSpan.FromSeconds(10);
	public static AntiCheatObservation Instance { get; } = new();

	private readonly Dictionary<string, DateTime> _lastNotifications = new(StringComparer.Ordinal);
	private readonly object _sync = new();

	public bool Enabled { get; set; }
	public int DamageThreshold { get; set; } = DefaultDamageThreshold;
	public string LogDirectory { get; set; } = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.Personal),
		"My Games",
		"Terraria",
		"ZazaObservations");

	public ObservationRecord? ObserveDamage(string playerName, int damage, bool criticalHit)
	{
		if (!Enabled || damage < DamageThreshold)
		{
			return null;
		}

		return Record(
			$"damage:{NormalizeName(playerName)}",
			"Suspicious damage",
			$"{playerName}: {damage} damage{(criticalHit ? " (critical)" : "")}; threshold {DamageThreshold}");
	}

	public ObservationRecord? ObserveMinions(
		string playerName,
		int observedSlots,
		int expectedBaseSlots,
		int buffAndTableBonus = 0)
	{
		if (!Enabled)
		{
			return null;
		}

		int allowedSlots = expectedBaseSlots + buffAndTableBonus + MinionBonusAllowance;
		if (observedSlots <= allowedSlots)
		{
			return null;
		}

		return Record(
			$"minions:{NormalizeName(playerName)}",
			"Suspicious minion count",
			$"{playerName}: {observedSlots} minion slots; allowed {allowedSlots}");
	}

	public ObservationRecord? Record(
		string key,
		string category,
		string details)
	{
		lock (_sync)
		{
			DateTime now = DateTime.UtcNow;
			if (_lastNotifications.TryGetValue(key, out DateTime last)
				&& now - last < NotificationCooldown)
			{
				return null;
			}

			_lastNotifications[key] = now;
			var record = new ObservationRecord(
				now,
				category,
				details);

			try
			{
				Directory.CreateDirectory(LogDirectory);
				string path = Path.Combine(
					LogDirectory,
					$"observations-{now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.log");
				File.AppendAllText(
					path,
					record.ToString() + Environment.NewLine);
			}
			catch (IOException)
			{
				// UI should still receive the observation when file logging is unavailable.
			}
			catch (UnauthorizedAccessException)
			{
				// UI should still receive the observation when file logging is unavailable.
			}

			return record;
		}
	}

	private static string NormalizeName(string playerName)
	{
		return (playerName ?? string.Empty).Trim().ToUpperInvariant();
	}
}

public readonly record struct ObservationRecord(
	DateTime TimestampUtc,
	string Category,
	string Details)
{
	public override string ToString()
	{
		return $"[{TimestampUtc:o}] {Category}: {Details}";
	}
}
