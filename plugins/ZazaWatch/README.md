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

Repeated observations of the same player/category are rate-limited to one per
10 seconds. Entries are shown in the panel, written to the TerrariaModder
client session log, and appended to
`TerrariaModder/core/logs/zaza-watch-YYYY-MM-DD.log`.

This is a client-side heuristic. PvP damage is only observable when this client
receives that hit; the plugin cannot inspect damage dealt between other players
unless the server broadcasts it. Minion capacity and projectile state can also
be incomplete or delayed on a lagging client. Treat journal entries as leads
for manual review, not proof.

## Build

Install TerrariaModder Core beside the game, then build with the directory that
contains its `core` folder:

```powershell
dotnet build plugins/ZazaWatch/ZazaWatch.csproj -c Release `
  -p:TerrariaModderDir="C:\Path\To\TerrariaModder"
```

The output folder contains `ZazaWatch.dll` and `manifest.json`; copy that folder
to `TerrariaModder/mods/zaza-watch/`.
