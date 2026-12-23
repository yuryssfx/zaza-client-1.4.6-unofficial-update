using System;
using Terraria.Zaza;

static void Assert(bool condition, string message)
{
	if (!condition)
	{
		throw new InvalidOperationException(message);
	}
}

var observer = new AntiCheatObservation
{
	Enabled = true,
	LogDirectory = System.IO.Path.Combine(
		System.IO.Path.GetTempPath(),
		"zaza-observation-tests")
};

Assert(observer.ObserveDamage("Player", 1999, false) is null,
	"Damage below threshold must be ignored.");
Assert(observer.ObserveDamage("Player", 2000, true) is not null,
	"Damage at threshold must be observed.");
Assert(observer.ObserveDamage("Player", 2500, true) is null,
	"Repeated damage must respect the 10-second cooldown.");
Assert(observer.ObserveMinions("Player", 11, 8, 0) is not null,
	"Minion count above allowance must be observed.");
Assert(observer.ObserveMinions("Player", 10, 8, 2) is null,
	"Configured buff/table bonus must be respected.");

Console.WriteLine("AntiCheatObservation tests passed.");
