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
- [umu-launcher](https://github.com/Open-Wine-Components/umu-launcher) (`umu-run`)
- A Proton build — umu auto-selects the latest UMU-Proton, or pick one in Settings
  (Steam's `~/.local/share/Steam/compatibilitytools.d` is scanned)
- The Evercold benchmark, downloaded and extracted (see folders below)

## Folders

| Folder | Default | Purpose |
| --- | --- | --- |
| Benchmark | `~/Games/ffxiv-benchmarks/evercold` | Extracted benchmark; must contain `game/ffxiv_dx11.exe` (and `game/sqpack/ex5` for graphics options to work) |
| Prefix | `~/Games/ffxiv-benchmarks/prefix` | umu/Proton prefix root; created automatically on first run (the prefix lands at `<root>/pfx`) |
| Config | `~/Games/ffxiv-benchmarks/ffxivConfig` | XIVBench settings (`xivbench-settings.json`) and run logs (`logs/`) |

All three are selectable in the main window (and persisted).

## Build & run

```sh
dotnet build src/XIVBench/XIVBench.csproj
./src/XIVBench/bin/Debug/net10.0/XIVBench
```

## Using it

1. Point **Benchmark** at the extracted Evercold folder (validated on select:
   `game/ffxiv_dx11.exe` must exist; a missing `game/sqpack/ex5` warns that
   graphics options won't work as expected).
2. **Start benchmark** runs the benchmark; **Character creation** runs it in
   character-creation mode (`Bench.CharacterCreation=1`).
3. After a successful run the score and average FPS are read from the
   benchmark's `ffxivbenchmarklauncher.ini` (`[SCORE]` section) and shown.
4. **Settings** opens the second window with every option from the reference
   launcher: umu-run executable, Proton build, environment variables
   (`WINEESYNC=1 WINEFSYNC=1 DXVK_LOG_LEVEL=none DXVK_HUD=fps,gpuload` by
   default), the five graphics presets, and the full graphics tab (display
   mode, resolution/scale/dynamic resolution/upscaler, anti-aliasing,
   reflections, grass, shadows, effects, movement physics). Settings save on
   close, like the reference launcher.

Every run logs its full command line, environment, stdout and stderr to
`<config>/logs/evercold-<timestamp>.log`.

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
```