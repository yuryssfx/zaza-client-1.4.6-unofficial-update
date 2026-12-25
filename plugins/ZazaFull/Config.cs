using TerrariaModder.Core.Config;

namespace ZazaFull
{
	public sealed class Config : ModConfig
	{
		public override int Version => 1;

		[Client, Label("Enable Zaza functionality")]
		public bool MasterEnabled { get; set; } = true;

		internal bool GodMode { get; set; }
		internal bool FullBright { get; set; }
		internal bool JourneyMenu { get; set; }
		internal bool InstantRespawn { get; set; }
		internal bool InfiniteMana { get; set; }
		internal bool InfiniteReach { get; set; }
		internal bool ExtendedPickupRange { get; set; }
		internal bool ExtendedPlacementRange { get; set; }
		internal bool InfiniteMinions { get; set; }
		internal bool Noclip { get; set; }
		internal bool MouseTeleport { get; set; } = true;
		internal bool FreeCamera { get; set; }
		internal bool RevealMap { get; set; }
		internal bool AutoKillProjectiles { get; set; }
		internal bool KillAura { get; set; }
		internal bool TileBrush { get; set; }
		internal bool EraseBrush { get; set; }
		internal bool WallBrush { get; set; }
		internal bool LiquidBrush { get; set; }
		internal bool BuilderMenu { get; set; }

		internal int BrushSize { get; set; } = 3;
		internal int KillAuraRadius { get; set; } = 20;
		internal int MinionCapacity { get; set; } = 100;
	}
}
