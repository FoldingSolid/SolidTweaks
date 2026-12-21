# Changelog

## Unreleased

- Renamed SolidPatches to SolidTweaks. The new BepInEx ID is `FoldingSolid.SolidTweaks` and settings are stored in `FoldingSolid.SolidTweaks.cfg`.

## 1.3.2

- Added `RechargePosition` for both Scanner meter styles. The default, `NearCursor`, places the meter 42 HUD units below the crosshair. Choose `Top` or `Bottom` for a centered meter five HUD units from that edge.
- Position changes take effect on the next scan, including when the overcharge ring falls back to the battery.
- Moved build instructions, testing steps and guidance on adding patches from the player README to `DEVELOPMENT.md` in the repository.

## 1.3.1

- Changed the Scanner defaults to `VignetteAndGlitch`, `Yellow` and `ShortGlitch`, with `VignetteIntensity` and `ScanVolume` both set to 1. Existing preferences are preserved.
- Raised the maximum `ScanVolume` multiplier to 2.
- Measured the outer edges of the animated Scanner brackets to close the gap between the translucent background and the corners.

## 1.3.0

- Added `FitMarkerBackground` to keep the Scanner fill inside the animated corners. It works independently of `FixFloatingScanNodes`.
- Added `RememberModMenu` for REPOConfig 1.4.0. Reopening MODS restores the search text and last opened mod for the current game session.
- Removed the expanding wave from the effect list. Existing wave combinations retain their other effects. Wave-only settings migrate to `None`.

## 1.2.3

- Added `GlitchSweepAndVignette` to play the camera glitch, sweep and vignette together with a single sound. Moved `None` to the end of the effect list.
- Changed every sweep to a pixelated 180-row animation with 12 steps over 0.65 seconds (about 18 FPS). The meter and other HUD elements keep their normal update rates.
- Matched `ScanColor = Yellow` to the stamina text's base color to avoid sampling temporary white flashes.

## 1.2.2

- Moved both recharge meters to the top center, five HUD units below the edge.
- Added `VignetteAndGlitch` and the `ScanColor` setting. The sweep, vignette and meter share one of five colors. Blue preserves the original cyan shade.
- Changed the ready indicator to brighten the selected color before fading out.

## 1.2.1

- Raised the default vignette intensity from 0.42 to 0.60 and extended the pulse from 0.16 to 0.24 seconds. Added `VignetteIntensity` for tuning the effect.
- Added eight vanilla sounds and a silent option through `ScanSound`, with a separate `ScanVolume` control. The default is `MapOpen` at 80% volume.
- Separated the camera glitch animation from its audio to prevent overlapping cues.

## 1.2.0

- Added `ReplaceScannerUI` for both REPO Scanner display modes. The replacement hides status text and uses a segmented battery meter, an overcharge ring or no meter.
- Added local scan effects through `ScanEffect`. Successful scans trigger the selected effect once. Pressing the key during cooldown leaves it alone.
- Kept `FixFloatingScanNodes` independent so players can use the marker fix with Scanner's original display.

## 1.1.2

- Added independent toggles for the SaveKeeper F7 menu and F9 restore shortcuts.
- Prevented duplicate F9 no-save warnings while a popup is open. Pressing F9 after dismissal shows the warning again.

## 1.1.1

- Made the Level Scaling button slide in with the left side of the main menu on startup.

## 1.1.0

- Adapted four fixes from Factor's ModpackFixes 1.3.0. SolidPatches skips them when ModpackFixes is loaded.
- Fixed oversized Ping It brackets on scaled objects and reduced flickering on carried item labels.
- Added a multiplayer fallback for objects missing PhotonTransformView.
- Added configurable null checks for value screens, tumbling, eye tracking and optional REPOAlchemy cauldrons. The first suppressed exception per method is logged.
- Added host-side recovery for embedded level items and temporary protection on first grab of stuck valuables. Placement checks test candidate positions before moving an item.

## 1.0.0

- Added a projection check for REPO Scanner markers that collapse into floating dots near the camera.
- Added bottom-center placement and upward menu animation for the Better Cosmetics token display.
- Added a configurable visible coin limit and cleanup for token display clones.
- Added plain lobby names for LateJoinPlus.
- Added a rejoin compatibility patch for LateJoinPlus 1.2.2 and SharedUpgradesPlus 1.7.0.
- Added independent switches, version checks and startup logging for optional patches.
