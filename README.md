# SolidPatches

SolidPatches adds configurable fixes to R.E.P.O. and supported mods. Customize Scanner's HUD, remember the last MODS search, manage SaveKeeper shortcuts and adjust menu animations. The plugin applies patches at runtime and leaves the original DLLs unchanged.

## Installation

1. Install BepInExPack and SolidPatches with your mod manager, or place `SolidPatches.dll` under `BepInEx/plugins`.
2. Install the mods you want to use separately. Use one copy of each. Menu and HUD changes run on each player's machine. Test lobby, rejoin and item recovery changes on the host.
3. Launch once to generate `BepInEx/config/FoldingSolid.SolidPatches.cfg`. Check the SolidPatches log entries for installed and skipped groups. Restart after editing the file.

The version numbers in the headings identify the target mods. For the SolidPatches release history, see the [changelog](https://github.com/FoldingSolid/SolidPatches/blob/main/CHANGELOG.md).

## Better Cosmetics 1.1.0

| Setting | Default | Effect |
| --- | --- | --- |
| CenterTokenDisplay | true | Center the token panel at the bottom of the canvas and slide it upward with the right side of the main menu. |
| SafeTokenCleanup | true | Prevent the extra destruction effect on display coins when their stack is being removed. |
| AdjustVisibleStack | true | Change the visual coin limit. |
| VisibleCoins | 5 | Show at most 1–10 coins per stack. The numeric balance stays unchanged. |

The empty stack keeps its dim placeholder. Only coins spawned by Better Cosmetics receive the cleanup flag. Vanilla token objects and save data are untouched.

## LateJoinPlus 1.2.2

| Setting | Default | Effect |
| --- | --- | --- |
| PlainLobbyName | true | Use the mod's untagged room name when it would normally add a prefix. |
| SharedUpgradesRejoin | true | With SharedUpgradesPlus 1.7.0, run LateJoinPlus's rejoin filter on the returned team snapshot and skip the incompatible legacy patch. |

The rejoin fix requires both mods. It does not provide upgrade sharing by itself. A build with the replacement rejoin postfix already present skips this patch group.

Use unmodified target DLLs when testing. Disabling a SolidPatches option cannot reverse changes already saved into another DLL. Keep any backups outside the plugins folder.

## REPO Scanner 1.4.3

### Scanner HUD

SolidPatches replaces Scanner's legacy and modern status displays with a text-free recharge meter. A successful scan triggers a local screen effect and sound. Pressing the key during cooldown leaves the current animation alone.

These are the defaults for a new profile in `BepInEx/config/FoldingSolid.SolidPatches.cfg`. Updating the plugin preserves existing choices.

```ini
[REPO Scanner]
ReplaceScannerUI = true
ScanEffect = VignetteAndGlitch
ScanColor = Yellow
VignetteIntensity = 1
ScanSound = ShortGlitch
ScanVolume = 1
RechargeStyle = Battery
RechargePosition = NearCursor
FitMarkerBackground = true
FixFloatingScanNodes = true
```

Set `ReplaceScannerUI = false` and restart to restore Scanner's original display and disable the added effects and sound. Both marker fixes work independently.

### Screen effects and colors

| ScanEffect | What you see |
| --- | --- |
| `Vignette` | Brief colored shading around the screen edges. |
| `TinyGlitch` | The game's short camera glitch. |
| `VignetteAndGlitch` (default) | The edge shading and camera glitch together. |
| `None` | No screen effect. The sound and meter still work. |

`ScanColor` applies to the vignette and recharge meter. Choose `Blue` (the original cyan), `Red`, `Yellow`, `Green` or `White`. Yellow follows the stamina text's base color, ignoring temporary white flashes. If the stamina UI is unavailable, the scanner uses a fallback yellow.

`VignetteIntensity` ranges from 0 to 1. The vignette lasts 0.24 seconds before fading out.

### Scan sound

Choose one `ScanSound` per successful scan. The camera glitch uses the selected cue, so combined effects play only one sound. Set `ScanVolume` from 0 to 2. Zero mutes the cue, 1 uses the original volume and 2 requests twice the original gain. Loud clips may reach the game audio limit sooner.

| ScanSound | Vanilla source |
| --- | --- |
| `MapOpen`, `MapClose` | Map tool opening or closing |
| `TinyGlitch`, `ShortGlitch` | Camera glitches |
| `Upgrade` | Upgrade activation |
| `MenuTick`, `MenuConfirm`, `MenuHover` | Menu navigation |
| `None` | No added sound |

### Recharge meter

Keep `Create GUI = true` in Scanner's own `Kistras-Scanner.cfg`. Pick a style and position in SolidPatches. Both meters brighten when the cooldown ends and then fade away.

| RechargeStyle | Appearance |
| --- | --- |
| `Battery` (default) | Segmented meter using the tool battery textures when available. |
| `OverchargeRing` | Circular meter using the overcharge HUD sprite. Falls back to the battery if unavailable. |
| `None` | Hide the meter while keeping your chosen screen effect and sound. |

| RechargePosition | Placement |
| --- | --- |
| `NearCursor` (default) | Fixed 42 HUD units below the crosshair. It stays centered when the mouse moves. |
| `Top` | Centered five HUD units below the top edge. |
| `Bottom` | Centered five HUD units above the bottom edge. |

To keep the previous top-center placement, set `RechargePosition = Top`. Changes made through the in-game config menu apply on the next scan.

### Marker fixes

`FitMarkerBackground` defaults to true. The translucent fill follows the outer edges of all four corner graphics as they animate. This only affects markers created by Scanner.

`FixFloatingScanNodes` defaults to true. Scanner markers fade out when their projected bounds exceed twice the viewport width or height, cross the camera plane or contain invalid coordinates. The game can show them again during the same scan when the projection recovers. This applies to all scanner categories and keeps carts scannable. It does not change the scan radius or duration.

## Fixes adapted from ModpackFixes 1.3.0

These four groups are enabled by default. If BepInEx loads Factor's ModpackFixes, SolidPatches skips all four to avoid duplicate hooks, even if individual options are disabled in the original. The other SolidPatches groups still run. To use the built-in versions, run without ModpackFixes and configure these sections in `FoldingSolid.SolidPatches.cfg`. Settings from the original plugin are not imported.

| Section | Settings and behavior |
| --- | --- |
| PingItFix | Requires Ping It. `FixShrunkBounds` removes oversized bounds proxies on scaled items. `FixCarriedFlicker` keeps labels stable while carrying an item. `CarriedLookAngle` defaults to 45 degrees and `LookConeGraceSeconds` to 0.45 seconds. ScalerCore is optional. |
| SetPositionNullGuard | `EnableSetPositionNullGuard` handles multiplayer objects missing PhotonTransformView and updates the transform and rigidbody for objects in a loaded game scene. |
| RuntimeNullGuards | `EnableRuntimeNullGuards` controls four checks. Toggle them individually with `GuardValueScreenUpdateValue`, `GuardPlayerTumbleFixedUpdate`, `GuardPlayerEyesLookAtTransform` and `GuardAlchemyCauldronGetRecipe` (optional REPOAlchemy). Each guarded method logs its first suppressed NullReferenceException. Disable the relevant check when diagnosing repeated errors. |
| SpawnUnclipFix | `EnableSpawnUnclipFix` controls recovery on the host or in single-player. `EnableSpawnDepenetration` checks level items and valuables after generation. `MinPenetrationThreshold` defaults to 0.025 m. `MaxLocalShiftDistance` limits the direct push to 1.25 m. A fallback search may move the item farther. `EnableFirstGrabUnstuckGrace` protects a stuck valuable on first grab for `FirstGrabGraceSeconds` (2 seconds). |

The host tests possible positions before moving an item. The search excludes truck and extraction rooms and stays within the original room when known. Set `VerboseLogging` in `[Debug]` to true for detailed diagnostics.

## REPOConfig 1.4.0

With `RememberModMenu = true` under `[REPOConfig]`, closing and reopening **MODS** restores your search and the last mod settings page you opened. Clearing the search clears the remembered filter. Both the search and selection reset when the game closes.

SolidPatches tracks the selected mod by GUID, so reordering the list keeps the correct page selected. REPOConfig still prompts you about unsaved changes. Set `RememberModMenu = false` and restart to disable menu memory.

[ImprovedMessaging 1.1.0](https://github.com/FoldingSolid/ImprovedMessaging) optionally adds Ctrl+A, Ctrl+C, Ctrl+X and Ctrl+V to **Mod Search**. SolidPatches remembers the edited query whether you type or paste it.

## LevelScaling 2.1.1

`SlideLevelScalingButton` defaults to true. The Level Scaling button moves with the left panel during the first main menu animation. The lobby and pause buttons keep their usual behavior.

## SaveKeeper 1.4.0

Under `[SaveKeeper]` in the SolidPatches config, set `EnableF7` to false to disable the save menu shortcut or `EnableF9` to false to disable the restore shortcut. Both default to true and follow your key rebindings. Repeated F9 presses cannot stack no-save warnings. Dismiss the warning to open it again with F9. Automatic save protection and shortcuts from other mods are unaffected.

## Testing

1. Check the startup log for installed or skipped groups and any Harmony errors. A missing optional mod is expected to be skipped.
2. Open and close the main menu at different resolutions. Check the panel's position, coin count and animation. Watch for CoinStack errors on scene changes.
3. Host a named lobby and check its name from a second client. Test the toggle with a fresh lobby.
4. With both multiplayer mods, have a player disconnect and rejoin after upgrades change. Compare their expected levels and check the log for a failed SharedUpgradesRejoinLevels patch.
5. Scan a cart from several steps away, then walk close and turn while the marker is active. Check for floating dots, normal distant markers and unchanged vanilla discovery effects.

6. With Ping It installed, ping a scaled item and carry it while looking briefly away. Check the bracket size and label animation.
7. On the host, check an embedded valuable after level generation and on first grab. Verify its position on a second client and check that ordinary items and carts remain in place.
8. Test the value display, tumbling, eye movement and multiplayer object positioning during joins and scene changes. Check the log for guard warnings.
9. Launch with ModpackFixes and confirm SolidPatches reports that the four shared groups are left to the original plugin.

10. Start the game from the desktop. Check that Level Scaling slides in with the logo, opens on click and stays in place when returning from settings.

11. Press F9 repeatedly in the main menu with no active save, then dismiss the warning and try again. Expect one popup at a time and a fresh warning after dismissal. Test each shortcut toggle independently and check that Escape still closes the save menu.

12. Test both Scanner GUI versions. Scan, press again during cooldown and scan again when ready. Check for text, duplicate pulses, meter timing and overlap with a held tool. Repeat after changing levels and with the ring selected. Check that cooldown presses are silent and that TinyGlitch plays only the chosen sound. Try None with TinyGlitch to check muting. Test VignetteAndGlitch. Compare Yellow with the stamina text and check all five colors. Check all three positions with both meters, including after changing the position between scans and resizing the window.

13. Filter MODS, open a mod, close the menu and reopen it. Verify the filter and right panel return. Clear the filter and repeat. Cancel an unsaved-changes prompt and check that the last confirmed selection is restored.
14. Scan a cart and a small valuable while moving the camera. Check that the fill stays within the brackets at different aspect ratios and during both animations.

## Building

Run `build.bat` on Windows with the .NET SDK installed. The project reads R.E.P.O. assemblies from the default Steam installation and BepInEx from Gale's Default profile. Override the locations with `build.ps1 -ManagedDir <REPO_Data/Managed> -BepInExDir <BepInEx>`. No optional mod DLLs are required to compile.

The Release DLL is in `bin/Release/netstandard2.1/`. Add a 256 × 256 icon.png beside the build script to generate `SolidPatches-1.3.2.zip` in the repository root. Use `build.bat -BuildOnly` to skip packaging.

## Adding patches

Put each mod's hooks in a file under `src/Patches/Mods/`. Register its GUID in ModCompatibility and add a soft dependency in Plugin.cs. Bind switches in Configuration, then register the group in PatchManager.Install. Validate the target signature before installing hooks. Use a separate group for each fix that can work independently.

## Credits

PingItFix, SetPositionNullGuard, RuntimeNullGuards and SpawnUnclipFix were adapted from [ModpackFixes 1.3.0 by Factor](https://thunderstore.io/c/repo/p/Factor/ModpackFixes/).

Integrates with Better Cosmetics by Zyhloh, LateJoinPlus by RicketyWrecked, SharedUpgradesPlus by Vippy and REPO Scanner by Kistras. No third-party mod DLLs are included.
