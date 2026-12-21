using BepInEx.Configuration;

namespace SolidPatches.Core
{
    internal sealed class Configuration
    {
        internal readonly bool Center, Cleanup, Stack, PlainName, Rejoin, FixFloatingScanNodes, SlideLevelScalingButton;
        internal readonly int Limit;
        internal Configuration(ConfigFile file)
        {
            const string bc = "Better Cosmetics";
            const string lj = "LateJoinPlus";
            SlideLevelScalingButton = file.Bind("LevelScaling", "SlideLevelScalingButton", true, "Slide the Level Scaling button in with the left panel during the main menu intro.").Value;
            FixFloatingScanNodes = file.Bind("REPO Scanner", "FixFloatingScanNodes", true, "Hide scanner markers with invalid or oversized projections until they recover.").Value;
            Center = file.Bind(bc, "CenterTokenDisplay", true, "Slide the token panel up into the bottom center of the main menu.").Value;
            Cleanup = file.Bind(bc, "SafeTokenCleanup", true, "Skip the duplicate vanilla destruction effect on display coins.").Value;
            Stack = file.Bind(bc, "AdjustVisibleStack", true, "Change the visual stack without changing the token balance.").Value;
            Limit = file.Bind(bc, "VisibleCoins", 5, new ConfigDescription("Maximum visible coins per stack.", new AcceptableValueRange<int>(1, 10))).Value;
            PlainName = file.Bind(lj, "PlainLobbyName", true, "Use LateJoinPlus's untagged room name.").Value;
            Rejoin = file.Bind(lj, "SharedUpgradesRejoin", true, "Adapt the legacy rejoin patch for SharedUpgradesPlus 1.7.0.").Value;
        }
    }
}
