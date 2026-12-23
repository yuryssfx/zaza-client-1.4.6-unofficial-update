using TerrariaModder.Core.Config;

namespace ZazaWatch
{
	public sealed class Config : ModConfig
	{
		public override int Version => 1;

		[Client, Label("Monitor enabled"), Description("Enable client-side monitoring and journaling.")]
		public bool Enabled { get; set; }

		[Client, Label("High PvP damage threshold"), Description("Log actual damage received from a PvP hit at or above this value."), Range(1, 10000)]
		public int DamageThreshold { get; set; } = 2000;

		[Client, Label("Extra minion-slot allowance"), Description("Additional allowance for remote stat-sync uncertainty and the summoning buff/table."), Range(0, 8)]
		public int MinionSlotAllowance { get; set; } = 2;
	}
}
