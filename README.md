# Shortcut Cleaner

A small Windows app that finds shortcuts leading nowhere and removes them. It checks ordinary shortcuts to files and
folders as well as shortcuts to games installed through Steam, GOG, Ubisoft Connect, Epic Games, EA and Riot Games.

![Shortcut Cleaner](docs/screenshot.png)

## How to use it

1. Choose a folder. The drop-down list suggests the desktop and the Start menu, both personal and shared.
2. Decide whether to include subfolders, then click **Scan**.
3. Review the list. Shortcuts that work are never shown. Everything on the list is selected by default.
4. Click **Delete selected** and confirm. The shortcuts go to the Recycle Bin if the drive supports it.

The interface is available in Polish (default) and English. Use the **Język / Language** menu to switch.

Only the shortcut files are removed, never the files or games they point to. If a shortcut is in a shared folder, Windows
may ask for administrator rights.

## What the status means

- **Dead**: the target is certainly gone, for example a deleted file or an uninstalled game.
- **Uncertain**: the target could not be confirmed, for example because its drive is disconnected. Check these before
  deleting them.

| Shortcut | How it is checked |
| --- | --- |
| File or folder | The target path exists |
| Steam | The game has a manifest in one of the Steam libraries, and its folder exists |
| GOG | The game is registered in Windows, or its info file is in the game folder |
| Ubisoft Connect | The game is registered in Windows, and its folder exists |
| Epic Games | The launcher has a manifest for the game, and its folder exists |
| Riot Games | The game folder listed in the launcher's data exists |
| EA | The target path exists. For `origin2://` and `link2ea://` links, an installed game can be confirmed, but a missing one is only reported as uncertain |
| Battle.net | The target path exists. Links that go through the launcher are always reported as uncertain |
| Microsoft Store and Xbox apps | The app is installed |
| Windows Installer shortcuts | The product is installed |
| Other links (`name://`) | A program is registered for the link type and still exists |

Web links are treated as working. The app does not connect to the internet.

## Requirements

Windows 10 (version 1903 or later) or Windows 11. The app is a single `.exe` file and needs no installation. It uses
.NET Framework 4.8, which is part of these systems.

## Building

Install the [.NET SDK](https://dotnet.microsoft.com/download) (8 or later), then run:

```
dotnet build -c Release
dotnet test -c Release
```

The app is created at `src/ShortcutCleaner/bin/Release/net48/ShortcutCleaner.exe`.

## License

[MIT](LICENSE)
