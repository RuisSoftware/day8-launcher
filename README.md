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
| `day8-launcher` CLI (`info`, `list`, `join`) | works (0.1) |
| Content sync (server mods, SHA-256 cache, per-server folder) | next |
| Window UI (Avalonia) | next |
| Steam sign-in + join tokens | after Day8Core client mode |

## Try it
```
dotnet run --project src/Day8.Launcher.Cli -- info
dotnet run --project src/Day8.Launcher.Cli -- list
dotnet run --project src/Day8.Launcher.Cli -- join <server id>
```
`join` starts the game and connects. Steam must be running. Add `--dry-run` to only print the command.

## How it starts the game
- **Windows:** runs `7DaysToDie.exe` from the Steam game folder. That path skips EAC; the game uses Steam through its `steam_appid.txt`.
- **Linux:** `proton run 7DaysToDie.exe`, with the Proton version Steam uses for app 251570 (from `config.vdf`), plus `STEAM_COMPAT_DATA_PATH` / `STEAM_COMPAT_CLIENT_INSTALL_PATH`.
- **Arguments:** `-ConnectToServerIP=… -ConnectToServerPort=…`. With content sync also `-UserDataFolder=<per-server folder>`.

**Ownership:** the launcher only accepts a Steam install (a Steam app manifest must exist). The real check happens on the Day8 server: it runs the game's own Steam ticket check, with Family Sharing denied by default. See day8-core `docs/ARCHITECTURE.md` §7.6.
