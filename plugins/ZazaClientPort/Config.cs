using TerrariaModder.Core.Config;

namespace ZazaClientPort
{
	public sealed class Config : ModConfig
	{
		public override int Version => 1;

		[Client, Label("God mode"), Description("Repeatedly enable local invulnerability.")]
		public bool GodMode { get; set; }

		[Client, Label("Infinite mana"), Description("Keep local mana at its current maximum.")]
		public bool InfiniteMana { get; set; }

		[Client, Label("Instant respawn"), Description("Clear the local respawn timer.")]
		public bool InstantRespawn { get; set; }

		[Client, Label("Infinite minions"), Description("Raise the local minion slot capacity while enabled.")]
		public bool InfiniteMinions { get; set; }

		[Client, Label("Track players"), Description("Show connected players and their last client-visible positions.")]
		public bool TrackPlayers { get; set; }

		[Client, Label("Minion capacity"), Description("Capacity used while Infinite Minions is enabled."), Range(1, 100)]
		public int MinionCapacity { get; set; } = 100;
	}
}
