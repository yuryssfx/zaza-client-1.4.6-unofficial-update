# Zaza Watch

A client-only TerrariaModder plugin that records potentially unusual multiplayer
observations. It does not block actions, modify packets, submit reports, or
automatically label players as cheaters.

## First test build

The plugin exposes a small panel with Monitor and Journal tabs. Press `F7` to
open it, then enable monitoring. It records:

- PvP damage actually applied to the local player at or above the configurable
  threshold (default `2000`), including a source player when Terraria provides
  one.
- Remote players whose currently visible minion-slot total exceeds their
  replicated capacity plus the configured allowance (default `+2`).
- The local player's main inventory when the total stack of an item type
  increases by `1000` or more per second (configurable).

Only the first alert per player is shown. It remains in the panel until that
player leaves the world; a new player using the same slot can trigger a fresh
alert. Entries are written to the TerrariaModder client session log and appended to
`TerrariaModder/core/logs/zaza-watch-YYYY-MM-DD.log`.

This is a client-side heuristic. PvP damage is only observable when this client
receives that hit; the plugin cannot inspect damage dealt between other players
unless the server broadcasts it. Minion capacity and projectile state can also
be incomplete or delayed on a lagging client. The monitor scans visible active
projectiles once per second and stops the minion scan if runtime fields cannot
be read safely. Treat journal entries as leads
for manual review, not proof.

Terraria does not expose other players' full inventories to this client, so the
rapid-inventory check only observes your own 50 main inventory slots. A large
legitimate pickup or transfer can trigger it; it is not proof of duplication.

## Build

Install TerrariaModder Core beside the game, then build with the directory that
contains its `core` folder:

```powershell
dotnet build plugins/ZazaWatch/ZazaWatch.csproj -c Release `
  -p:TerrariaModderDir="C:\Path\To\TerrariaModder"
```

The output folder contains `ZazaWatch.dll` and `manifest.json`; copy that folder
to `TerrariaModder/mods/zaza-watch/`.
