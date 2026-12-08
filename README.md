# BoxBox

[日本語](README.ja.md) | **English**

BoxBox is a pitwall for **iRacing** and **Le Mans Ultimate (LMU)**. It runs as a [SimHub](https://www.simhubdash.com/) plugin and opens a full-screen race strategy and timing screen on a PC sub-monitor (designed for 1920×1080). It is built for my own use, but anyone is welcome to try it.

> **Status: early version.** Tested with iRacing in a real SimHub install. LMU support has not been tried in a session yet. See [Known limitations](#known-limitations).

## Features

- **Fuel and stints**: average use over the last 5 laps, laps remaining and fuel to the finish. The plan respects the tank size, so it works for endurance races: fuel to add if you pit now (capped at the tank), stops still needed, laps on a full tank, and the pit window (the laps at whose end you can box and still finish with the remaining stops). Laps through the pit lane and outlier laps are left out of the average. Laps to go use the median of recent clean laps, and lap-limited races count laps.
- **Timing table**: position in your class, car number, tyre (D = dry, W = wet), manufacturer, gap, interval to the car ahead (blue when closing, orange when growing), last and best lap, pit stop count and the last pit lane time. Cars in the pits show "IN PIT" with elapsed seconds.
- **Pit exit prediction**: the position you would rejoin in if you pitted now, shown as a dashed "PIT EXIT" row in the timing table, on the track map and in the fuel panel, with the cars you would come out behind and ahead of. The pit loss is measured from your own stops and remembered per track (median of the last three, in `PluginsData\BoxBox\PitLoss.txt`); on a track without a measurement it uses the value from the settings (60 s by default).
- **Track map**: every car as a dot on the track outline (you in yellow, your class in white, other classes in grey, cars in the pit lane in cyan). The outline comes from SimHub's own map records when it has one, so it shows without driving. Otherwise BoxBox records your first clean lap and saves it.
- **Header**: time remaining, lap (and total laps in lap races), incident count (iRacing; team total in team races), sim time of day (iRacing), local time and the current flag.
- **SimHub properties**: values such as `Fuel.LapsRemaining`, `Fuel.AddNow`, `Fuel.StopsToFinish`, `Fuel.PitWindowOpenLap`, `Pit.ExitPosition`, `Incidents.Player` and `Timing.Ahead.Interval` are published under the BoxBox plugin, so a wheel DDU built in Dash Studio can use them too.

Planned next: LMU Virtual Energy.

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

- **LMU not yet tried in a session.** Field names were checked against the installed SimHub's `GameReaderCommon.dll` and iRacing was tested live. Fields are looked up by name, so a missing one will not crash the plugin; SimHub's log shows `BoxBox: SimHub field not found: ...` once.
- **Fuel to finish** in a timed race is an estimate from the time remaining and your typical lap time.
- **Track map:** the outline is taken from BoxBox's saved maps (`PluginsData\BoxBox\TrackMaps`), then from SimHub's map records (`PluginsData\<game>\MapRecords`). Without either, it appears after your first clean lap. If it comes out mirrored, tick "mirror the track map" on the BoxBox settings page.
- **Tyres in iRacing** are read from iRacing's shared memory, because SimHub turns iRacing's compound index into letters that do not say dry or wet. A car whose compound is not known yet shows no badge.
- **Incident limit:** the incident count is shown, but not the session's incident limit.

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
