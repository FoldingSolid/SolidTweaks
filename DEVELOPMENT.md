# SolidTweaks development

## Testing

Test lobby, rejoin and item recovery changes on the host.

1. Check the startup log for installed or skipped groups and any Harmony errors. A missing optional mod is expected to be skipped.
2. Open and close the main menu at different resolutions. Check the panel's position, coin count and animation. Watch for CoinStack errors on scene changes.
3. Host a named lobby and check its name from a second client. Test the toggle with a fresh lobby.
4. With both multiplayer mods, have a player disconnect and rejoin after upgrades change. Compare their expected levels and check the log for a failed SharedUpgradesRejoinLevels patch.
5. Scan a cart from several steps away, then walk close and turn while the marker is active. Check for floating dots, normal distant markers and unchanged vanilla discovery effects.

6. With Ping It installed, ping a scaled item and carry it while looking briefly away. Check the bracket size and label animation.
7. On the host, check an embedded valuable after level generation and on first grab. Verify its position on a second client and check that ordinary items and carts remain in place.
8. Test the value display, tumbling, eye movement and multiplayer object positioning during joins and scene changes. Check the log for guard warnings.
9. Launch with the plugin identified by `ModCompatibility.FactorFixes` and confirm the log reports that SolidTweaks skipped the four shared fixes.

10. Start the game from the desktop. Check that Level Scaling slides in with the logo, opens on click and stays in place when returning from settings.

11. Press F9 repeatedly in the main menu with no active save, then dismiss the warning and try again. Expect one popup at a time and a fresh warning after dismissal. Test each shortcut toggle independently and check that Escape still closes the save menu.

12. Test both Scanner GUI versions. Scan, press again during cooldown and scan again when ready. Check for text, duplicate pulses, meter timing and overlap with a held tool. Repeat after changing levels and with the ring selected. Check that cooldown presses are silent and that TinyGlitch plays only the chosen sound. Try None with TinyGlitch to check muting. Test VignetteAndGlitch. Compare Yellow with the stamina text and check all five colors. Check all three positions with both meters, including after changing the position between scans and resizing the window.

13. Filter MODS, open a mod, close the menu and reopen it. Verify the filter and right panel return. Clear the filter and repeat. Cancel an unsaved-changes prompt and check that the last confirmed selection is restored.
14. Scan a cart and a small valuable while moving the camera. Check that the fill stays within the brackets at different aspect ratios and during both animations.

## Building

Run `build.bat` on Windows with the .NET SDK installed. The project reads R.E.P.O. assemblies from the default Steam installation and BepInEx from Gale's Default profile. Override the locations with `build.ps1 -ManagedDir <REPO_Data/Managed> -BepInExDir <BepInEx>`. No optional mod DLLs are required to compile.

The Release DLL is in `bin/Release/netstandard2.1/`. Add a 256 × 256 icon.png beside the build script to generate `SolidTweaks-1.3.2.zip` in the repository root. Use `build.bat -BuildOnly` to skip packaging.

## Adding patches

Put each mod's hooks in a file under `src/Patches/Mods/`. Register its GUID in ModCompatibility and add a soft dependency in Plugin.cs. Bind switches in Configuration, then register the group in PatchManager.Install. Validate the target signature before installing hooks. Use a separate group for each fix that can work independently.
