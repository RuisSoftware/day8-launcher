# Day8 Launcher

The player launcher for **Day8**, by Steel Hull Studio. Day8 is a platform for modded 7 Days to Die servers.

What it does:
- shows the Day8 server list;
- downloads a server's mods automatically;
- starts 7 Days to Die (without EAC) and connects.

It runs on Windows and on Linux (through Proton).

## Status
| Part | State |
|---|---|
| `Day8.Launcher.Core`: find Steam, 7 Days to Die and Proton; server list; Steam A2S ping/players; start + connect | works (0.1) |
| `day8-launcher` CLI (`info`, `list`, `join`) | works |
| **Window app `Day8Launcher` (Avalonia)**: server browser, details, Play, direct connect, play without server, settings | works (0.2) |
| Detached start (systemd-run --user on Linux, setsid fallback; Windows direct) + auto-join via `-SessionInvite` | works; auto-join to be confirmed in-game |
| Content sync (server mods, SHA-256 cache, per-server folder) | next |
| Steam sign-in + join tokens | after Day8Core client mode |

![Day8 Launcher](docs/screenshot-servers.png)

## Install
- Linux: `curl -fsSL https://day8.steelhullstudio.nl/downloads/launcher/install.sh | bash` (app menu entry "Day8 Launcher")
- Windows: `Day8Launcher-win-x64.exe` from https://day8.steelhullstudio.nl/launcher/
- Build yourself: `scripts/build.sh` (single files in `dist/`, no .NET needed to run them)

## Try it from source
```
dotnet run --project src/Day8.Launcher.Cli -- info
dotnet run --project src/Day8.Launcher.Cli -- list
dotnet run --project src/Day8.Launcher.Cli -- join <server id>
```
`join` starts the game and connects. Steam must be running. Add `--dry-run` to only print the command.

## How it starts the game
- **Windows:** runs `7DaysToDie.exe` from the Steam game folder. That path skips EAC; the game uses Steam through its `steam_appid.txt`.
- **Linux:** `proton run 7DaysToDie.exe`, with the Proton version Steam uses for app 251570 (from `config.vdf`), plus `STEAM_COMPAT_DATA_PATH` / `STEAM_COMPAT_CLIENT_INSTALL_PATH`.
- **Detached:** on Linux the start is a transient systemd user unit (`day8-7dtd-<time>`), or setsid if systemd is missing. The game keeps running when the launcher closes. Output goes to `~/.local/share/day8/logs/game-start.log`.
- **Arguments:** `-SessionInvite=STM<ip>:<port>` makes the game join from the main menu (the game's own invite system; `-ConnectToServerIP/Port` only pre-fill the IP field). Also `-SkipNewsScreen=true` and `-AllowJoinConfigModded=true`. With content sync also `-UserDataFolder=<per-server folder>`.
- **Off-screen screenshot** (for docs): `Day8Launcher --screenshot out.png [--settings]`.

**Ownership:** the launcher only accepts a Steam install (a Steam app manifest must exist). The real check happens on the Day8 server: it runs the game's own Steam ticket check, with Family Sharing denied by default. See day8-core `docs/ARCHITECTURE.md` §7.6.
