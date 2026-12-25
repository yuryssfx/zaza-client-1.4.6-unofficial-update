# Zaza Full

A separate TerrariaModder panel and chat-command plugin intended to reproduce
the Zaza client feature set on Terraria 1.4.6.1. It does not replace
TerrariaModder's F6 menu and does not use the F6 menu for Zaza controls.

Open the Zaza panel with the plugin keybind (F7 by default). The chat command
prefix remains `.`, and commands are intercepted locally before normal Terraria
chat delivery.

Build and source layout:

```powershell
dotnet build plugins/ZazaFull/ZazaFull.csproj -c Release `
  -p:TerrariaModderDir="C:\Path\To\TerrariaModder"
```
