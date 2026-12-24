# Zaza Client Port

This is a source-first, independent TerrariaModder plugin project intended to
reimplement selected behavior from the legacy Zaza client on Terraria 1.4.6.1.
It does not embed or redistribute Terraria source code, and it does not include
the anti-cheat monitor.

## Included in this first port pass

- In-game panel with Player, Travel, and Players tabs.
- Local god-mode, infinite-mana, instant-respawn, and minion-capacity toggles.
- One-shot teleport to the current world's configured spawn.
- Client-visible active-player list with last-known coordinates.

## Not yet ported

The old executable contains substantially more code than these features,
including free camera/noclip, map teleport, full-bright, reach and pickup
changes, kill aura/auto-kill, tile and wall brushes, schematics, inventory and
appearance inspection, and other UI or packet-related behavior. These are not
implemented by this initial source drop. Network-flooding, chat-spam, and
player-harassment behaviors are intentionally excluded.

Features that depend on private Terraria fields are resolved reflectively and
can be version-sensitive. The project has **not been compiled or tested in
game**; do not treat this branch as a ready-to-install plugin.

## Build configuration

The project expects TerrariaModder Core and the target Terraria installation
next to the repository, or paths supplied as MSBuild properties:

```powershell
dotnet build plugins/ZazaClientPort/ZazaClientPort.csproj -c Release `
  -p:TerrariaModderDir="C:\Path\To\TerrariaModder" `
  -p:TerrariaExe="C:\Path\To\Terraria.exe"
```
