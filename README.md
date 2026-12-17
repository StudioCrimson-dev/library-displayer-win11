# Library Displayer for Windows

A desktop app that shows chosen Steam collections as shelves of games, made for presenting to a room.
This is the Windows 10 and 11 build of [Library Displayer](https://github.com/StudioCrimson-dev/library-displayer).
Built with [Avalonia](https://avaloniaui.net/) and .NET 10.

## Download

Get the latest version from the [Releases](../../releases) page. Each release has:

| File | What it is |
| --- | --- |
| `LibraryDisplayer-<version>-win-x64-setup.exe` | Installer for most PCs. Adds a Start menu entry and an uninstaller. No administrator rights needed. |
| `LibraryDisplayer-<version>-win-x64-portable.zip` | The app as a single `LibraryDisplayer.exe`. Unzip it anywhere and run it. |
| `...-win-arm64-...` | The same, for Windows on Arm PCs such as Snapdragon laptops. |

Neither needs .NET installed. You need the Steam app installed and signed in.

The app isn't code-signed yet, so the first time you run it, Windows SmartScreen may say
"Windows protected your PC". Select **More info**, then **Run anyway**.

## Use it

1. Tick the collections you want to show. Nothing is ticked to begin with. This page lists every
   collection name, so do this before sharing your screen.
   Tick **Display wishlist** to add your Steam wishlist as its own shelf.
2. Select **Show my games**. From then on the app opens straight to the shelves.
3. Press **F11** for full screen with larger covers, and **Esc** to leave.

**Dark mode** switches the colors, and the app remembers it. Light mode is easier to read on a projector
in a lit room.

Sort by achievements, completion, playtime, reviews or release date, and filter by progress, genre
or number of players. Untick **Group by collection** to rank everything on one shelf. The banner shows
the top game for the current sort, and never one that Steam marks for nudity or sexual content.

Select a game to read about it, or to hide it.

## Where your data is kept

| What | Where |
| --- | --- |
| Settings, ticked collections, API key | `%APPDATA%\Library Displayer` |
| Game details and artwork cache | `%LOCALAPPDATA%\Library Displayer` |

Uninstalling leaves these folders, so reinstalling keeps your choices. Delete them to remove everything.

## Playtimes (optional)

Names and artwork need no setup. To add playtimes, get a key from
<https://steamcommunity.com/dev/apikey> and paste it into the first page. It is saved only on your
computer, in `%APPDATA%\Library Displayer\settings.json`. Never commit it.

## What stays private

- Only games in the ticked collections, and your wishlist if ticked, are requested from Steam.
- Games you have hidden in Steam are always left out.
- Games that Steam flags for adult sexual content are left out unless you turn that off. The flags
  can miss games, so look through the shelves before presenting.

## How it works

| Data | Source |
| --- | --- |
| Collections | The Steam app's local files, read-only. The Web API doesn't provide them. |
| Names, descriptions, artwork | Steam Web API, `IStoreBrowseService/GetItems` |
| Wishlist | Steam Web API, `IWishlistService/GetWishlist`. Needs no key, but Game details must be public in your Steam privacy settings. |
| Achievements | Your public Steam profile, or `ISteamUserStats/GetPlayerAchievements` if you add a key. Totals for wishlisted games come from `IPlayerService/GetGameAchievements`. |
| Playtimes | Steam Web API, `IPlayerService/GetOwnedGames` |

Details and artwork are cached, so shelves you have opened before also work offline.

The Barlow fonts in `Assets/Fonts` are used under the SIL Open Font License.

## Build it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). To run from source:

```powershell
dotnet run
```

To make the exe, the portable zip and, if [Inno Setup 6](https://jrsoftware.org/isinfo.php) is installed
(`winget install JRSoftware.InnoSetup`), the installer, in the `dist` folder:

```powershell
.\build.ps1                          # x64
.\build.ps1 -Arch arm64 -Version 1.2.0
```

## Making a release

Every push to `main` is built by GitHub Actions; the files are attached to the run as artifacts.
To publish them on the Releases page:

1. Open the **Actions** tab, then **Build Windows app**.
2. Select **Run workflow**, enter a version such as `1.0.0`, and select **Run workflow**.

Pushing a tag such as `v1.0.0` does the same.

## Keeping up with the main repository

The app code is shared with the main repository. Only these files differ for Windows:

- `LibraryDisplayer.csproj`: Windows runtimes and single-file, self-contained publishing
- `app.manifest`: Windows 10/11 compatibility, per-monitor DPI, runs without administrator rights
- `Program.cs`: marks the app as Windows-only
- `Services/SteamLocalLibrary.cs`: finds Steam through the registry and the default install folders
- `Services/AppPaths.cs`, `Services/AppSettings.cs`: Windows settings and cache folders
- `build.ps1`, `installer/`, `.github/workflows/build.yml`, and this README

To bring in new features, copy the other changed files across from the main repository.

## License

Copyright (C) 2026 StudioCrimson

Library Displayer is free software: you can redistribute it and/or modify it under the terms of the
GNU General Public License as published by the Free Software Foundation, either version 3 of the
License, or (at your option) any later version.

Library Displayer is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY;
without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
GNU General Public License for more details.

You should have received a copy of the GNU General Public License along with Library Displayer.
If not, see <https://www.gnu.org/licenses/gpl-3.0.html>.

The Barlow fonts in `Assets/Fonts` are not covered by this license. They are used under the
SIL Open Font License 1.1; see `Assets/Fonts/OFL.txt`.
