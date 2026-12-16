# Day8 Launcher

The player launcher for **Day8**, by Steel Hull Studio. Day8 is a platform for modded 7 Days to Die servers.

What it does:
- shows the Day8 server list;
- downloads a server's mods automatically;
- starts 7 Days to Die (without EAC) and connects.

It runs on Windows and on Linux (through Proton).

![Day8 Launcher](docs/screenshot-servers.png)

## Install
- **Windows:** in Terminal (right-click Start), run `irm https://day8.steelhullstudio.nl/win/ | iex`.
  It installs to `%LOCALAPPDATA%\Day8\Launcher` with Start menu and desktop shortcuts. No administrator rights needed.
- **Linux:** run `curl -fsSL https://day8.steelhullstudio.nl/downloads/launcher/install.sh | bash`.
  It installs to `~/.local/share/day8/launcher` with app menu and desktop shortcuts.
- **Releases:** the files are on the [GitHub releases](../../releases) page and at https://day8.steelhullstudio.nl/launcher/, and soon on [Nexus Mods](https://www.nexusmods.com/7daystodie/mods/8998).
  The launcher updates itself after that.

## Updates
- The launcher always runs the newest version of your update channel (stable, or development in Settings).
  At every start a small window checks for a new launcher and installs it before the launcher opens. There is no skip.
- The download is checked against the SHA-256 in `latest.json` before anything changes.
- The running launcher never replaces its own file. The new version installs itself after the old one has closed,
  keeps the old one as `<launcher>.previous`, and starts. If the new version does not start, the previous version is
  put back and started again, and that build is not tried again. The next release installs as normal.
- Offline: try again, or start the current version (joining servers needs the internet anyway).
- A graphics driver that crashes the window: start with `DAY8_SOFTWARE_RENDER=1` for software rendering.
- Coming from 0.4.1 or older: that old launcher updates itself in the background and then fails to restart
  ("Could not load file or assembly 'System.IO.Pipes'"). The new version is already installed by then: close the
  launcher and open it again. This happens once; from 0.4.2 on the update window installs updates safely.

## Build
- `scripts/build.sh` builds self-contained single files for Windows and Linux into `dist/`. Players need no .NET to run them.
- The `.github/workflows/build.yml` workflow builds every push.
- A `vX.Y.Z` tag publishes a release. The Windows files are signed through SignPath; see [CODE_SIGNING.md](CODE_SIGNING.md).

## Try it from source
```
dotnet run --project src/Day8.Launcher.Cli -- info
dotnet run --project src/Day8.Launcher.Cli -- list
dotnet run --project src/Day8.Launcher.Cli -- join <server id>
```
`join` starts the game and connects. Steam must be running. Add `--dry-run` to only print the command.

Servers with their own HTML screens (HUD, menus, character creator) need **Day8 NUI**, the HTML engine. The launcher shows its size and downloads it the first time. That is about 210 MB, about 490 MB on disk, kept once for all servers. A stopped download continues next time. You can also join without it; the server's screens then do not show. `day8-launcher nui` shows the installed version, `--no-nui` on `join` skips it, and the licences are under Settings → About.

## How it starts the game
- **Day8 profile:** a shadow game folder in the Day8 data folder. It links to the real install and has its own `Mods` folder, holding 0_TFP_Harmony, Day8Core and the server's mods. Your own mods and the real install are never touched. On Linux these are symbolic links; on Windows they are directory junctions, which need no administrator rights.
- **Windows:** runs `7DaysToDie.exe`, which skips EAC; `SteamAppId` ties it to Steam.
- **Linux:** `proton run 7DaysToDie.exe`, with the Proton version Steam uses for app 251570 (from `config.vdf`), plus `STEAM_COMPAT_DATA_PATH` / `STEAM_COMPAT_CLIENT_INSTALL_PATH`.
- **Detached:** on Linux the start is a transient systemd user unit (`day8-7dtd-<time>`), or setsid if systemd is missing. The game keeps running when the launcher closes. Output goes to `~/.local/share/day8/logs/game-start.log`.
- **Arguments:** `-day8join=<ip>:<port>` makes Day8Core connect as soon as the game is ready, which skips the main menu and the spawn dialog. Also `-skipintro`, `-SkipNewsScreen=true` and `-AllowJoinConfigModded=true`, and `-day8loadscreen=<folder>` when the server has a loading screen theme.
- **Off-screen screenshot** (for docs): `Day8Launcher --screenshot out.png [--settings]`.

**Ownership:** the launcher only accepts a Steam install (a Steam app manifest must exist). The real check happens on the Day8 server: it runs the game's own Steam ticket check, with Family Sharing denied by default. See day8-core `docs/ARCHITECTURE.md` §7.6.

## License
Copyright (C) 2026 Steel Hull Studio.

The Day8 Launcher is free software under the GNU General Public License, version 3 or later; see [LICENSE](LICENSE).
You may use, study, change and share it. If you distribute a changed version, you must publish its source code under the same license.
Third-party components keep their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
7 Days to Die is a trademark of The Fun Pimps; Day8 is not affiliated with The Fun Pimps or Valve.
