# BoxBox

[日本語](README.ja.md) | **English**

BoxBox is a pitwall for **iRacing** and **Le Mans Ultimate (LMU)**. It runs as a [SimHub](https://www.simhubdash.com/) plugin and opens a full-screen race strategy and timing screen on a PC sub-monitor (designed for 1920×1080). It is built for my own use, but anyone is welcome to try it.

> **Status: early version.** Only fuel and the timing table work so far, and it has not yet been tested in a real SimHub session. See [Known limitations](#known-limitations).

## Features

- **Fuel**: average use over the last 5 laps, laps remaining, fuel needed to the finish and how much to add. Laps through the pit lane and outlier laps are left out of the average.
- **Timing table**: position in your class, gap, interval to the car ahead (blue when closing, orange when growing), last and best lap, pit stop count and the last pit lane time. Cars in the pits show "IN PIT" with elapsed seconds.
- **Header**: time remaining, lap count and local time.
- **SimHub properties**: values such as `Fuel.LapsRemaining`, `Fuel.ToAddToFinish` and `Timing.Ahead.Interval` are published under the BoxBox plugin, so a wheel DDU built in Dash Studio can use them too.

Planned next: track map, tyre compound, sim time and LMU Virtual Energy.

## Supported games

| Game | Status |
| --- | --- |
| iRacing | Supported (via SimHub's game data) |
| Le Mans Ultimate | Supported (via SimHub's game data) |

BoxBox reads SimHub's normalized game data (`StatusDataBase` and `Opponents`), so the same code serves both games.

## Requirements

- Windows 10 or 11
- [SimHub](https://www.simhubdash.com/) (the plugin targets .NET Framework 4.8, which SimHub already uses)
- A second monitor for the pitwall screen (recommended)
- To build from source: .NET SDK 8 or later, or Visual Studio 2022

## Install

### From GitHub Releases

1. Download the latest release from the [Releases page](https://github.com/MasahiroIto/boxbox-pitwall/releases).
2. Close SimHub.
3. Copy `BoxBox.Plugin.dll` and `BoxBox.Core.dll` into the SimHub install folder (the folder that holds `SimHubWPF.exe`, by default `C:\Program Files (x86)\SimHub\`). Windows may ask for administrator permission.
4. If Windows blocks the downloaded files, right-click each DLL, open **Properties** and tick **Unblock**.
5. Start SimHub and allow the plugin when it asks.

### Build from source

```powershell
git clone https://github.com/MasahiroIto/boxbox-pitwall.git
cd boxbox-pitwall

# Only if SimHub is not in C:\Program Files (x86)\SimHub\
$env:SIMHUB_INSTALL_PATH = "D:\SimHub\"

dotnet build src/BoxBox.Plugin -c Release -p:DeployToSimHub=true
```

The build references the DLLs of your installed SimHub. `DeployToSimHub=true` copies `BoxBox.Plugin.dll` and `BoxBox.Core.dll` into the SimHub folder after the build. Close SimHub first, and run the shell as administrator if the folder is write-protected.

## Usage

1. Start SimHub and pick **BoxBox** in the left menu.
2. Choose the monitor to show the pitwall on.
3. Press **Open pitwall** (「ピットウォールを開く」). Tick **Open when SimHub starts** to open it automatically next time.
4. Start iRacing or LMU and drive. Press **Esc** on the pitwall screen to close it.

The settings screen is currently in Japanese only.

## Known limitations

- **Not yet tested in real SimHub.** The plugin was type-checked against stub SimHub APIs only. If the build fails, compare with the `PluginSdk` sample that ships with SimHub.
- **SimHub field names** such as `GaptoClassLeader`, `IsCarInPitLane` and `PositionInClass` are based on documentation. The plugin looks fields up by name, so a missing one will not crash it; SimHub's log shows `BoxBox: SimHub field not found: ...` once.
- **Fuel to finish** is an estimate for timed races, based on time remaining and your recent lap times.
- **Track map (planned, iRacing):** iRacing does not provide a track outline, so the map will only appear after the first lap has been recorded.
- **Tyre compound (planned, LMU):** it is not yet confirmed whether LMU exposes the tyre compound of other cars.

## Project layout

| Folder | Contents |
| --- | --- |
| `src/BoxBox.Core` | Game-independent logic: fuel, timing table, pit tracking (netstandard2.0) |
| `src/BoxBox.Plugin` | SimHub plugin and the WPF pitwall window (.NET Framework 4.8) |
| `tests/BoxBox.Core.Tests` | xUnit tests for `BoxBox.Core` |

## Tests

```bash
dotnet test tests/BoxBox.Core.Tests
```

GitHub Actions runs the same tests on every push. The plugin needs SimHub's DLLs, so CI does not build it.

## License

[MIT](LICENSE) © 2026 Masahiro
