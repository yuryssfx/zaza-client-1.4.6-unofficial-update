# Zaza Full

A separate TerrariaModder panel and chat-command plugin intended to reproduce
the Zaza client feature set on Terraria 1.4.6.1. It does not replace
TerrariaModder's F6 menu. F6 exposes only the plugin master toggle; individual
feature switches remain in the separate plugin panel.

Open the Zaza panel with F7 and the player inspector with F8. The Players tab
lets you select a player; the inspector shows their live position, health, mana,
equipment, inventory, activity, and an animated Terraria character preview.
Teleport-to-mouse is available with F or `.tpm`; spawn teleport is available
with its configured keybind or `.spawn`. Map-click teleport is not implemented
and reports that limitation instead of setting an inactive toggle. `.off` disables the feature
switches; it is intentionally available only as a chat command.

The `.` command prefix is intercepted locally. Unknown commands produce
`Такой команды нет` and are consumed instead of being passed to Terraria.

Build and source layout:

```powershell
dotnet build plugins/ZazaFull/ZazaFull.csproj -c Release `
  -p:TerrariaModderDir="C:\Path\To\TerrariaModder"
```
