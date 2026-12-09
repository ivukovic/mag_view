# DDC/CI support matrix

The app intentionally separates three things:

1. **What the monitor OSD shows** — reproduced in the UI so the app feels familiar.
2. **What Windows can read** — used to initialise sliders and the header.
3. **What the app is allowed to write** — only standard VCP codes with a known meaning.

A row is interactive only when its VCP code is known and the monitor accepts writes. A value
that can be read but not written is shown live and marked `○`. Everything else stays visible
and disabled.

## Confirmed on the MAG 321CQF E18

These values were observed on the target unit during read-only probing.

| VCP | Control | Observed value | Notes |
|---|---|---|---|
| `0x0B` | Color temperature (raw) | `50 / 65535` | Readable, but the value is not a Kelvin temperature; not exposed. |
| `0x0C` | Position (probable) | `70 / 170` | Not a colour control; not exposed. |
| `0x10` | Brightness | `50–70 / 100` | A write (`50 → 51`) was confirmed. |
| `0x12` | Contrast | `70 / 100` | Read confirmed. |
| Color Preset / Color Temperature | `0x14` | `4–7` | **Cool** = 4, **Normal** = 5, **Warm** = 6, **Custom** = 7 on read; writes use `8` / `5` / `4` / `11` respectively. This is an interactive control. |
| `0x16` | Red gain | `50 / 100` | Read confirmed. |
| `0x18` | Green gain | `50 / 100` | Read confirmed. |
| `0x1A` | Blue gain | `50 / 100` | Read confirmed. |
| `0x60` | Input source | `0x12` | `0x0F` = DP, `0x11` = HDMI 1, `0x12` = HDMI 2 on this unit. |
| `0x62` | Speaker volume | `33 / 100` | Read confirmed; not part of the OSD pages reproduced here. |
| `0x6C` | Red black level | `50 / 100` | Read confirmed; not exposed in the current UI. |
| `0x6E` | Green black level | `50 / 100` | Read confirmed; not exposed in the current UI. |
| `0x70` | Blue black level | `50 / 100` | Read confirmed; not exposed in the current UI. |
| `0xCC` | OSD Language | `2 / 4` | Read and write confirmed. English = `0x02`, German = `0x04`; eight languages are advertised. Interactive control. |
| `0xE6` | FreeSync | `0 / 1` | Read confirmed. `SetVCPFeature` returns success, but the value does not change; exposed as read-only (`○`). |

## Readable but not writable

`0xE6` (FreeSync) was observed to follow the monitor OSD exactly:

| OSD state | `0xE6` |
|---|---|
| FreeSync OFF | `0` |
| FreeSync ON | `1` |

Writing `1` with `SetVCPFeature` reports success, but the value read back immediately and two
seconds later is still `0`, and the monitor OSD stays OFF. The firmware therefore accepts the
write and ignores it. The app shows FreeSync with a live value and the `○` marker instead of
offering a toggle.

Game Mode and Pro Mode were changed preset by preset through the OSD while every readable code in
`0x00`–`0xFF` was snapshotted (re-measured 2026-12-09, firmware FW.013). Only `0x10` (Brightness)
and `0x12` (Contrast) moved. Color Temperature `0x14` stayed `5` (Normal), the RGB gains
`0x16`/`0x18`/`0x1A` stayed `50`, and Display Application `0xDC` stayed `2` for every preset:

| Preset | Brightness | Contrast | Not visible over DDC/CI |
|---|---|---|---|
| Game Mode: User | 70 | 70 | |
| Game Mode: FPS | 90 | 70 | |
| Game Mode: Racing | 85 | 80 | |
| Game Mode: RTS | 80 | 80 | |
| Game Mode: RPG | 80 | 60 | |
| Pro Mode: User | 70 | 70 | |
| Pro Mode: Anti-Blue | 60 | 60 | turns on Low Blue Light |
| Pro Mode: Movie | 70 | 70 | turns on HDCR |
| Pro Mode: Office | 55 | 100 | |
| Pro Mode: sRGB | 70 | 70 | |
| Pro Mode: Eco | 70 | 70 | |

Changing Color Temperature in the OSD moves `0x14` and `0x0C` (Color Temperature Request) and
nothing else. The RGB gains stay `50` in every mode:

| OSD Color Temperature | `0x14` read | `0x0C` read |
|---|---|---|
| Cool | 4 | 126 |
| Normal | 5 | 70 |
| Warm | 6 | 40 |
| Custom RGB | 7 | 70 |

Writes were verified by reading `0x14` back 1.5 s later: `8` → Cool (4), `5` → Normal (5),
`4` → Warm (6), `11` → Custom (7). Writing `6` or `7` puts the monitor into states the OSD
does not list (read back as `10` and `1`), so the app never writes them.

As the preset table shows, the monitor's preset itself cannot be read or switched over DDC/CI. In the app, choosing
a preset writes its measured Brightness/Contrast pair and nothing else; the OSD keeps its current
preset, and preset-internal effects such as Low Blue Light and HDCR are not applied. The
header shows a preset the app applied while Brightness and Contrast still match that pair.
Otherwise it shows a guess with `?` when exactly one preset has the live pair. Several presets
share 70/70, so that pair stays `—`.
Night Vision, AI Vision and the remaining OSD-only entries have no reachable control and stay
display-only.

## Advertised capabilities

The monitor returns this MCCS capabilities string (read-only):

```text
vcp(02 04 05 08 0B 0C 10 12 14(01 04 05 06 07 08 0A 0B) 16 18 1A
     6C 6E 70 AC AE B6 C0 C6 C8 C9 CA CC(00 02 03 04 05 08 09 0A 0D)
     D6(05) DC(00 01 02 03 04) DF 60(11 12 0F) 62 8D FF)
mccs_ver(2.0) mpu_ver(01) model(FALCON)
```

This confirms that `0x87` Sharpness is not advertised at all, and that the only advertised
vendor-specific code without a value list is `0xFF`. The Color Temperature and Language lists
in the catalog follow the values advertised here.

## No reply on the MAG 321CQF E18

These standard codes were probed and the monitor returned no value. The matching UI rows stay
display-only and are marked `✕`:

| VCP | Control | Result |
|---|---|---|
| `0x87` | Sharpness | No reply — disabled |
| `0x8A` | Saturation | No reply — not supported |
| `0x90` | Hue | No reply — not supported |
| `0x92` | (undefined) | No reply |

## Standard mapping kept for other units

| VCP | Control | Status |
|---|---|---|
| `0x87` | Sharpness | Standard MCCS mapping. The row becomes interactive only if the monitor returns a value; otherwise it is disabled and the app reports a rejection if a write is refused. |

## Shown but disabled

The following OSD entries have no verified standard VCP mapping on this monitor. They are
rendered exactly where they appear in the monitor menu, with the reference value, but cannot
be changed by the app:

- Gaming: Game Mode, Night Vision, AI Vision, Response Time, MPRT, Refresh Rate, Alarm Clock,
  Smart Crosshair, HDMI Console Mode
- Professional: Pro Mode presets, Low Blue Light, HDCR, MPRT, Image Enhancement
- Image: Screen Size
- Settings: Transparency, OSD Time out, Power Button, Info. On Screen, HDMI CEC, Reset

Input Source and PIP/PBP are not part of the menu in this build. `0x60` is still read to show the
active input in the header, and it is excluded from profiles.

## Why not guess?

A VCP code is a byte. Sending an unknown value to an unknown code can change an unrelated
setting, blank the display or put the monitor into a state that is awkward to recover from.
The project therefore keeps unknown features read-only until their behaviour has been observed
and documented. Features that can be read but not written are marked `○` rather than being
presented as controllable.

## Profiles

A profile snapshots every code in `OsdCatalog.ProfileCodes`: `0x10`, `0x12`, `0x14`, `0x16`,
`0x18`, `0x1A`, `0xCC` and `0xE6`. Input Source (`0x60`) is excluded so applying a profile
cannot switch the input and black out the screen. FreeSync is stored for reference only —
`0xE6` is skipped on apply because the firmware ignores writes. Color Temperature is converted
from the readback space (4–7) to the write space (8 / 5 / 4 / 11) when a profile is applied, and
every value is re-read after writing so the UI shows what the monitor actually reports. RGB gains
are written before Color Temperature because writing an RGB gain forces the monitor into Custom
mode and would otherwise overwrite a saved Cool / Normal / Warm preset.

## Reporting a new capability

Include:

- monitor model and firmware version (footer of the OSD, for example `FW.013`);
- connection type and GPU;
- the VCP code and the exact value before and after the change;
- what changed on the monitor, including any side effects.

Open an issue with that information before sending a pull request that enables a new control.
