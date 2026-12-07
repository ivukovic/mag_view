# MSI MAG Control

A Windows desktop control panel for the **MSI MAG 321CQF E18** that rebuilds the monitor's
own on-screen menu and drives the settings that are actually reachable over **DDC/CI**.

The UI follows the monitor OSD page for page. Basic picture controls that are verified
over DDC/CI are interactive. Advanced OSD entries that the monitor does not expose over
DDC/CI stay visible where they belong, but are clearly marked, dimmed and non-interactive —
nothing pretends to work when it does not.

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D4)
![License](https://img.shields.io/badge/license-MIT-green)

## Download

**Latest release:** [Download MSI MAG Control for Windows](https://github.com/ivukovic/mag_view/releases/latest/download/MSI%20MAG%20Control.exe)

Click the link above to download `MSI MAG Control.exe` directly. No need to browse the Releases page.
2. Run the executable on Windows 10/11 (x64).
3. Enable **DDC/CI** in the monitor's OSD if the app cannot detect the display.

The release is a single-file, self-contained Windows x64 build. No separate .NET runtime installation is required. The `.pdb` debugging file is not needed to run the application.

> The application has been tested with the MSI MAG 321CQF E18 (firmware FW.013). Other monitor models and firmware versions are not verified.

![Gaming page](docs/screenshot-gaming.png)

## Why

MSI's OSD is the only official way to change most of the monitor's picture settings. This
project keeps the familiar layout on the desktop and adds what the built-in menu cannot do:

- mouse and keyboard control without reaching for the joystick;
- named profiles that can be saved and re-applied in one click;
- an honest view of which settings the monitor actually exposes over DDC/CI;
- live footer readout of Brightness, Contrast and Color Temperature that updates as you change values.

## Features

- **OSD-style interface** — the same pages, rows, values and joystick legend as the monitor:
  Gaming, Professional, Image and Settings.
- **Header preset readout** — the header shows which preset is active (`Gaming • FPS`,
  `Professional • User`, etc.). Presets are exclusive: selecting a Gaming preset clears
  Professional and vice versa. The preset is detected from the monitor at startup.
- **Native Windows shell** — standard title bar and caption buttons, Windows controls, and a
  palette that follows the current Windows light/dark theme and accent colour.
- **Honest capability model** — only controls with a verified VCP mapping become interactive.
- **Live values** — readable settings are loaded from the monitor at startup with retries for
  transient DDC/CI failures.
- **Monitor-reported ranges** — sliders use the maximum reported by the monitor, never a
  hard-coded range.
- **Profiles** — save, apply and delete snapshots of the readable picture settings. Input
  Source is excluded so applying a profile can never black out the display.
- **Multi-monitor aware** — a monitor picker appears when more than one DDC/CI display is
  present; MSI displays are preferred automatically.
- **Tray integration** — closing the window keeps the app running in the notification area.
- **Crash log** — unexpected errors are written to
  `%LOCALAPPDATA%\MSI MAG Control\crash.log` instead of failing silently.
- **Single instance** — starting a second instance focuses the already running window
  instead of opening a duplicate.

## Footer readout

The bottom right of the window shows live values that update whenever a setting changes:

```
Brightness: 70   Contrast: 70   Color Temp: Normal   FW.013
```

- **Brightness** — VCP `0x10`, read and written live from the monitor.
- **Contrast** — VCP `0x12`, read and written live from the monitor.
- **Color Temp** — VCP `0x14`, shown as Cool / Normal / Warm / Custom RGB.
- **FW.013** — firmware version for reference.

## Verified DDC/CI support

Measured on a MAG 321CQF E18 (FW.013) over HDMI 2:

| Setting | VCP | Read | Write | Notes |
|---|---|---|---|---|
| Brightness | `0x10` | ✅ 70 / 100 | ✅ | standard MCCS |
| Contrast | `0x12` | ✅ 70 / 100 | ✅ | standard MCCS |
| Red / Green / Blue Gain | `0x16` / `0x18` / `0x1A` | ✅ 50 / 100 | ✅ | Image → Color Temperature → Custom RGB |
| Input Source | `0x60` | ✅ 18 = HDMI 2 | ✅ | read for the header only; no page in this build |
| Sharpness | `0x87` | ❌ no reply | — | disabled; the unit does not expose it |
| Saturation / Hue | `0x8A` / `0x90` | ❌ no reply | — | not exposed by the monitor |
| RGB Black Level | `0x6C` / `0x6E` / `0x70` | ✅ 50 / 100 | — | not part of the OSD, not exposed in the UI |
| Color Temperature | `0x14` | ✅ 4–7 | ✅ | Cool / Normal / Warm / Custom — writes use 8 / 5 / 4 / 11 |
| Language | `0xCC` | ✅ 2 / 4 | ✅ | English = 2, German = 4; the eight supported languages are in the catalog |
| FreeSync | `0xE6` | ✅ 0 / 1 | ❌ ignored | value is read live, but the firmware accepts the write and does not change it |
| Game Mode / Pro Mode preset | — | ✅ mapped | ✅ | OSD preset → mapped Brightness + Contrast; the app writes the mapped pair |

> Values in the table are examples from the test unit — presets change Brightness and Contrast.
> VCP availability depends on firmware, GPU driver, cable and the active display mode. Some
> firmware accepts a write and silently ignores it — always verify the result on the monitor.

## Display-only entries

These are rendered in the UI to match the monitor menu, marked `✕`, and cannot be changed by
the app because the monitor provides no verified DDC/CI mapping:

- **Gaming** — Night Vision, AI Vision, Response Time, MPRT, Refresh Rate, Alarm Clock,
  Smart Crosshair, HDMI Console Mode
- **Professional** — Low Blue Light, HDCR, MPRT, Image Enhancement
- **Image** — Screen Size
- **Settings** — Transparency, OSD Time out, Power Button, Info. On Screen, HDMI CEC, Reset

Input Source and PIP/PBP are not part of the menu in this build. The active input is still shown
in the header for reference.

## How availability is shown

| Marker | Meaning |
|---|---|
| `●` | Live: the value was read from the monitor and can be written over DDC/CI |
| `○` | Read-only: the value is read live from the monitor, but the monitor ignores writes |
| `›` | Opens a submenu of options |
| `✕` | Display-only: shown for reference, not available over DDC/CI |

Read-only rows show the live value but are not interactive. Display-only rows are dimmed, show
a tooltip and repeat the explanation in the detail panel. A small legend in the navigation
footer (`● DDC/CI`, `○ read-only`, `✕ unavailable`) keeps the meaning visible.

## Localization

The app mirrors the 8 languages the monitor exposes via VCP `0xCC` so the UI stays in sync with
the monitor OSD language: English, Simplified Chinese, French, German, Italian, Spanish,
Russian and Portuguese. Changing the OSD language on the monitor (or selecting it in the app)
refreshes all visible text, including page titles, row names, headers and footer labels.

## Requirements

- Windows 10 or Windows 11 (x64)
- .NET 10 SDK to build; the self-contained publish needs no separate runtime
- DDC/CI enabled in the monitor OSD
- A connection path that carries DDC/CI (direct DisplayPort or HDMI is the safe choice;
  adapters, KVMs and some docks drop it)

## Build

```powershell
dotnet build .\MSI_MAG_Control.slnx -c Release
```

Run from source:

```powershell
dotnet run --project .\MSI_MAG_Control.csproj
```

Create a single-file, self-contained x64 build:

```powershell
dotnet publish .\MSI_MAG_Control.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o .\publish\single
```

The executable is written to `publish\single\MSI MAG Control.exe`. It includes the .NET
runtime and application dependencies, so users do not need to install .NET separately.
The `.pdb` file is for debugging and does not need to be distributed.

## Usage

1. Start the app. The header shows the active preset, the footer shows connection state and live
   Brightness / Contrast / Color Temperature.
2. Pick a page in the left navigation.
3. Select a row. Interactive rows open a slider or an option list in the right-hand panel.
4. Slider changes are sent automatically after a short debounce.
5. Open **Profiles** to save the current picture settings or re-apply a saved snapshot.

![Image page](docs/screenshot-image.png)

## Profiles

Profiles store every readable picture setting: Brightness, Contrast, Color Temperature, RGB gain
and Language. FreeSync is stored for reference but is never written back because the monitor
ignores writes to `0xE6`. Input Source is deliberately excluded. RGB gain is written before
Color Temperature because changing RGB forces the monitor into Custom mode, and every value is
clamped and re-read after writing.

```text
%APPDATA%\MSI MAG Control\profiles.json
```

The file is a plain JSON array of profile objects, written atomically, and stays compatible
with earlier builds. Rejected controls are listed in the status bar after an apply.

## Safety

- Only the standard VCP codes listed above are written.
- No factory-reset, firmware or manufacturer-specific commands are sent.
- Input Source is never part of a profile.
- Writes are clamped to the monitor-reported range.
- No network access, no telemetry, no background services.

## Troubleshooting

| Symptom | What to check |
|---|---|
| No window appears | Look at `%LOCALAPPDATA%\MSI MAG Control\crash.log`; the app reports unhandled errors there |
| “No DDC/CI monitor found” | Enable DDC/CI in the monitor OSD, use a direct DP/HDMI cable, press **RECONNECT** |
| “monitor rejected the value” | The firmware accepted the command but ignored it; verify in the monitor OSD |
| A slider is disabled (`✕`) | The monitor did not return a value for that VCP code, so the app cannot know what to write |
| Footer values look stale | Change the value again or press **RECONNECT** to re-read every supported code |
| Second app start does nothing | The app allows only one instance; the existing window is brought to front instead |

## Limitations and known issues

| Issue | Detail |
|-------|--------|
| **Sharpness (VCP `0x87`)** | The MAG 321CQF E18 does not reply to `0x87`. The row stays visible but is marked `✕` (display-only) and cannot be changed. The app now checks that a value was actually read before allowing any write, so no false "live" control is shown. |
| **FreeSync (VCP `0xE6`)** | Readable live, but the monitor firmware ignores writes. Marked `○` read-only. |
| **Saturation / Hue** | Not exposed by the monitor (`0x8A`, `0x90` no reply). |
| **Input Source** | Read for the header only. Switching is not exposed as a full OSD page in this build. |
| **DDC/CI transport** | Requires a direct DisplayPort or HDMI path. Adapters, KVMs and some docks drop DDC/CI. |
| **Platform** | Windows 10 / 11 x64 only. .NET 10 SDK required to build. |
| **Single instance** | Only one window can run at a time; a second start focuses the existing window. |

## What was changed (latest)

- **Sharpness fix**: `IsDdcWritable` now requires that a VCP value was actually read from the monitor (`_values.ContainsKey(code)`) before a control is treated as writable. Sharpness (`0x87`) no longer shows as `●` writable when the monitor does not reply; it is correctly shown as `✕` display-only.
- **Publish**: self-contained `win-x64` publish produces `publish\win-x64\MSI MAG Control.exe` which runs without a separate .NET runtime.

## Project layout

```text
Interop/          Win32 DDC/CI, display-mode and title-bar P/Invoke declarations
Models/           Profile and VCP value models
Osd/              OSD page/item model and the MAG 321CQF E18 menu catalog
Services/         DDC/CI access, profile persistence, display information and Windows theme
App.xaml          Theme resources and native-looking button, slider and text-box styles
MainWindow.xaml   OSD shell: header, navigation, content, joystick legend, footer
docs/             Capability matrix and screenshots
CHANGELOG.md      List of user-requested fixes and build history
```

See [`docs/DDC-SUPPORT.md`](docs/DDC-SUPPORT.md) for the capability matrix and the reasoning
behind each disabled entry.

## Contributing

Issues and pull requests are welcome. Please keep the capability model honest: a control may
only become interactive when its VCP code and value mapping have been verified on real
hardware. Include the monitor model, firmware version, connection type and observed
before/after values in any capability report.

## Disclaimer

This is an independent community project. It is not affiliated with, endorsed by or supported
by MSI. Use it at your own risk.

## License

[MIT](LICENSE)