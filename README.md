# XIVBench

Linux launcher for FFXIV benchmarks. First benchmark supported: **Evercold**
(the official FFXIV benchmark). Launches the benchmark executable directly
through **umu-launcher + Proton** — no game install, no Steam, no account
login, no Dalamud.

Graphics options and the launch command line are ported from
[doitsujin/ffxiv-benchmark-launcher](https://github.com/doitsujin/ffxiv-benchmark-launcher)
(wine-based); this project swaps bare wine for umu/Proton and adds a native
Avalonia UI.

## Requirements

- Linux with a Wayland or X11 session (native Wayland via Avalonia.Wayland, X11 fallback)
- [.NET 10 SDK](https://dotnet.microsoft.com/) to build
- Network access on first run — umu-launcher is downloaded into
  `$XDG_DATA_HOME/XIVBench/umu/` automatically (a system umu-run is the fallback)
- A Proton build — umu auto-selects the latest UMU-Proton, or pick one in Settings
  (Steam's `~/.local/share/Steam/compatibilitytools.d` is scanned)
- The Evercold benchmark, downloaded and extracted (see folders below)

## Storage

All app data lives under `$XDG_DATA_HOME/XIVBench` (default
`~/.local/share/XIVBench`):

| Path | Purpose |
| --- | --- |
| `xivbench-settings.json` | Persisted settings |
| `umu/` | Downloaded umu-launcher (`umu-run` + `umu_run.py`), used as the umu runtime |
| `logs/` | Per-run launch logs (`evercold-<timestamp>.log`) |

## Folders

The default folders are created on first launch if they do not exist.

| Folder | Default | Purpose |
| --- | --- | --- |
| Benchmark | `~/Games/ffxiv-benchmarks/evercold` | Extracted benchmark; must contain `game/ffxiv_dx11.exe` (and `game/sqpack/ex5` for graphics options to work) |
| Prefix | `~/Games/ffxiv-benchmarks/prefix` | umu/Proton prefix root; `drive_c` is created directly under it on first run |
| Config | `~/.xlcore/ffxivConfig` | An existing game config folder — XIVLauncher.Core's or XIVonLinux's `ffxivConfig`. Every file in it is copied into the prefix's `drive_c/users/steamuser/Documents/My Games/FINAL FANTASY XIV - A Realm Reborn` before each launch |

All three are selectable in the main window (and persisted).

## Build & run

Development build — a self-contained folder (many files, fine for running locally):

```sh
dotnet build src/XIVBench/XIVBench.csproj
./src/XIVBench/bin/Debug/net10.0/linux-x64/XIVBench
```

Deployment publish — bundles the .NET runtime and every assembly into a single
native linux-x64 executable, plus the two native rendering libs it needs (Skia,
HarfBuzz). No loose `.dll` assemblies (mirrors XIVonLinux):

```sh
dotnet publish src/XIVBench/XIVBench.csproj -c Release -o dist
./dist/XIVBench
```

## Using it

1. Point **Benchmark** at the extracted Evercold folder (validated on select:
   `game/ffxiv_dx11.exe` must exist; a missing `game/sqpack/ex5` warns that
   graphics options won't work as expected).
2. Point **Config** at an existing XIVLauncher.Core (`~/.xlcore/ffxivConfig`)
   or XIVonLinux config folder; its files are copied into the prefix's My Games
   folder on launch.
3. **Start benchmark** runs the benchmark; **Character creation** runs it in
   character-creation mode (`Bench.CharacterCreation=1`).
4. After a successful run the score and average FPS are read from the
   benchmark's `ffxivbenchmarklauncher.ini` (`[SCORE]` section) and shown.
5. **Settings** opens the second window with every option from the reference
   launcher: umu-run executable (empty = auto: the bundled umu under
   `XIVBench/umu/`, else the system one), Proton build, environment variables
   (`WINEESYNC=1 WINEFSYNC=1 DXVK_LOG_LEVEL=none DXVK_HUD=fps,gpuload` by
   default), the five graphics presets, and the full graphics tab. Settings
   save on close, like the reference launcher.

Every run logs its full command line, environment, stdout and stderr to
`$XDG_DATA_HOME/XIVBench/logs/evercold-<timestamp>.log`.

## How the launch works

```
umu-run <benchmark>/game/ffxiv_dx11.exe SYS.Language=1 SYS.Fps=0 ... (40 SYS.* args)
```

- `WINEPREFIX`/`STEAM_COMPAT_DATA_PATH` = the selected prefix folder
- `GAMEID=umu-ffxivbench` (protonfixes requires the `umu-*` shape)
- `STEAM_COMPAT_INSTALL_PATH` + `PRESSURE_VESSEL_FILESYSTEMS_RW` = the benchmark
  folder, so the benchmark can read its assets and write
  `ffxivbenchmarklauncher.ini` (score) back to the host
- Working directory = the benchmark folder (matches the reference launcher)
- The config folder's files are copied into
  `<prefix>/drive_c/users/steamuser/Documents/My Games/FINAL FANTASY XIV - A
  Realm Reborn` first (created if missing)
- The `[EVN]` section of `ffxivbenchmarklauncher.ini` is updated before launch
  (language, `SPEC_DX11=8`, screen size) — only when those keys already exist,
  exactly like the reference launcher's conservative edit

Verified on this machine (Dec 2026): umu-launcher 1.4.3 + UMU-Proton 11.0-2e,
steamrt4 runtime; prefix bootstrap, in-prefix commands, and host-side writes
from the working directory all confirmed. The command-line port was diffed
line-for-line against the reference Python launcher (defaults, character
creation, all five presets) via `--selftest`.

## Debug flags (headless, no UI)

```sh
XIVBench --print-settings   # resolved settings JSON
XIVBench --print-launch     # the umu-run command + environment for the current settings
XIVBench --selftest         # command lines for defaults / character creation / presets
XIVBench --ensure-umu       # download/refresh the bundled umu-launcher
XIVBench --deploy-config    # copy the config folder into the prefix's My Games folder
```