# SolidPatches

Optional compatibility and UI fixes for R.E.P.O. Install one plugin and enable the fixes you need. SolidPatches applies Harmony hooks at runtime. The target mods stay on disk unchanged.

## Installation

Install BepInExPack and place SolidPatches.dll under BepInEx/plugins. Install the target mods separately. Use one copy of each target mod. Players who want the menu fixes need SolidPatches on their own machine. Test the lobby and rejoin fixes on the host.

Start the game once to generate `BepInEx/config/FoldingSolid.SolidPatches.cfg`. Restart the game after changing settings. Missing mods and unsupported versions are skipped. Check the SolidPatches entries in the BepInEx log to see which groups loaded.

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

`FixFloatingScanNodes` defaults to true. Scanner markers fade out when their projected bounds exceed twice the viewport width or height, cross the camera plane or contain invalid coordinates. The game can show them again during the same scan when the projection recovers. This applies to all scanner categories and keeps carts scannable. It does not change the scan radius or duration.

## Testing

1. Check the startup log for installed or skipped groups and any Harmony errors. A missing optional mod is expected to be skipped.
2. Open and close the main menu at different resolutions. Check the panel's position, coin count and animation. Watch for CoinStack errors on scene changes.
3. Host a named lobby and check its name from a second client. Test the toggle with a fresh lobby.
4. With both multiplayer mods, have a player disconnect and rejoin after upgrades change. Compare their expected levels and check the log for a failed SharedUpgradesRejoinLevels patch.

5. Scan a cart from several steps away, then walk close and turn while the marker is active. Check for floating dots, normal distant markers and unchanged vanilla discovery effects.

## Building

Run `build.bat` on Windows with the .NET SDK installed. The project reads R.E.P.O. assemblies from the default Steam installation and BepInEx from Gale's Default profile. Override the locations with `build.ps1 -ManagedDir <REPO_Data/Managed> -BepInExDir <BepInEx>`. No optional mod DLLs are required to compile.

The Release DLL is in `bin/Release/netstandard2.1/`. Add a 256 × 256 icon.png beside the build script to generate `SolidPatches-1.0.0.zip` in the repository root. Use `build.bat -BuildOnly` to skip packaging.

## Adding patches

Put each mod's hooks in a file under `src/Patches/Mods/`. Register its GUID in ModCompatibility and add a soft dependency in Plugin.cs. Bind switches in Configuration, then register the group in PatchManager.Install. Validate the target signature before installing hooks. Use a separate group for each fix that can work independently.

## Credits

Integrates with Better Cosmetics by Zyhloh, LateJoinPlus by RicketyWrecked, SharedUpgradesPlus by Vippy and REPO Scanner by Kistras. No third-party mod DLLs are included.
