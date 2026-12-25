using TerrariaModder.Core.Config;

namespace ZazaFull
{
	public sealed class Config : ModConfig
	{
		public override int Version => 1;

		[Client, Label("God mode")] public bool GodMode { get; set; }
		[Client, Label("Full bright")] public bool FullBright { get; set; }
		[Client, Label("Journey menu")] public bool JourneyMenu { get; set; }
		[Client, Label("Instant respawn")] public bool InstantRespawn { get; set; }
		[Client, Label("Infinite mana")] public bool InfiniteMana { get; set; }
		[Client, Label("Infinite reach")] public bool InfiniteReach { get; set; }
		[Client, Label("Extended pickup range")] public bool ExtendedPickupRange { get; set; }
		[Client, Label("Extended placement range")] public bool ExtendedPlacementRange { get; set; }
		[Client, Label("Infinite minions")] public bool InfiniteMinions { get; set; }
		[Client, Label("Noclip")] public bool Noclip { get; set; }
		[Client, Label("Mouse teleport")] public bool MouseTeleport { get; set; }
		[Client, Label("Map teleport")] public bool MapTeleport { get; set; }
		[Client, Label("Free camera")] public bool FreeCamera { get; set; }
		[Client, Label("Reveal map")] public bool RevealMap { get; set; }
		[Client, Label("Track players")] public bool TrackPlayers { get; set; }
		[Client, Label("Auto kill projectiles")] public bool AutoKillProjectiles { get; set; }
		[Client, Label("Kill aura"), Description("Kill visible hostile NPCs near the player.")] public bool KillAura { get; set; }
		[Client, Label("Tile brush")] public bool TileBrush { get; set; }
		[Client, Label("Erase brush")] public bool EraseBrush { get; set; }
		[Client, Label("Wall brush")] public bool WallBrush { get; set; }
		[Client, Label("Liquid brush")] public bool LiquidBrush { get; set; }
		[Client, Label("Builder menu")] public bool BuilderMenu { get; set; }

		[Client, Label("Brush size"), Range(1, 50)] public int BrushSize { get; set; } = 3;
		[Client, Label("Kill aura radius"), Range(1, 100)] public int KillAuraRadius { get; set; } = 20;
		[Client, Label("Minion capacity"), Range(1, 100)] public int MinionCapacity { get; set; } = 100;
	}
}
