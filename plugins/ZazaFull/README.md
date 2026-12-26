# Zaza Full

A separate TerrariaModder panel and chat-command plugin intended to reproduce
the Zaza client feature set on Terraria 1.4.6.1. It does not replace
TerrariaModder's F6 menu. F6 exposes only the plugin master toggle; individual
feature switches remain in the separate plugin panel.

Open the Zaza panel with F7 and the separate player list with F8. Selecting a
player opens a detail view with username, health, mana, defense, PvP state,
navigation, teleport, spectate, reversible inventory/appearance cloning, an
animated Terraria character preview, equipment/dye slots, coins, ammo, and the
full 50-slot inventory. Right-click an item to duplicate it to your character;
hovering uses Terraria's item-slot tooltip.
The mouse-teleport hotkey and button can be enabled or disabled in the F7
Travel tab. Teleport-to-mouse is ignored while the fullscreen map, chat, or
main menu is open, and positions outside the world are rejected. Inspector
item slots use a fixed Terraria UI scale; the animated preview uses a cached
player clone and Terraria's player renderer without changing SpriteBatch state.
The preview pauses and refreshes its clone when any player is teleporting.
Teleport-to-mouse is available with F or `.tpm`; spawn teleport is available
with its configured keybind or `.spawn`. Map-click teleport is not implemented
and reports that limitation instead of setting an inactive toggle. `.off` disables the feature
switches; it is intentionally available only as a chat command.
The reference's button label is "Annoy Player"; its action remains disabled
because the old implementation repeatedly sent network effects to other players.

The `.` command prefix is intercepted locally. Unknown commands produce
`Такой команды нет` and are consumed instead of being passed to Terraria.

Build and source layout:

```powershell
dotnet build plugins/ZazaFull/ZazaFull.csproj -c Release `
  -p:TerrariaModderDir="C:\Path\To\TerrariaModder"
```
