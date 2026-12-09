# Changelog

## 1.2.1

### Added
- The app remembers the preset last applied from it, so the header still names it after a
  restart (for example Movie at 70/70) while Brightness and Contrast match.
- Saved profiles store the active preset and name it in the header when applied.

## 1.2.0

### Added
- The header shows HDR ON/OFF from the Windows advanced color state of the primary display.
  Resolution, refresh rate and HDR refresh when Windows display settings change.
- When no preset was applied from the app, the header guesses the active preset from a unique
  Brightness/Contrast pair and marks it with `?` (for example `FPS?`). 70/70 stays `—`.

## 1.1.0

### Fixed
- Game Mode / Pro Mode presets use values re-measured on the monitor. Office is 55/100, not
  50/70. DDC/CI cannot read or switch the monitor's preset, so a preset in the app writes only
  its Brightness/Contrast pair.
- The active preset is no longer guessed at startup. Several presets share 70/70, so the header
  showed a wrong preset. It now names a preset only after the app applied it, and only while
  Brightness and Contrast still match. Until then it shows `—` instead of a hardcoded "Office".
- Footer labels (Brightness, Contrast, Color Temperature) follow the app language.
- Removed the hardcoded `FW.013` footer text. The monitor reports `0` for VCP `0xC9`, so the
  firmware version cannot be read.
- The header shows `—` for HDR and for an unread FreeSync value instead of a hardcoded `OFF`.
  HDR state is not exposed over DDC/CI.
- Sharpness (`0x87`) is no longer offered as writable when the monitor does not return a value.

### Added
- Header shows the preset applied from the app (`Game Mode` / `Pro Mode` and its name).
  Applying a Gaming preset clears the Professional one and vice versa.
- Live footer readout of Brightness, Contrast and Color Temperature.
- Single instance: starting the app again focuses the running window, restoring it if minimized.
- Language switching refreshes row names, detail titles and slider labels. Missing Chinese
  navigation labels were added.

## 1.0.0
- First release.
