using BepInEx;
using BepInEx.Logging;
using SolidPatches.Core;

namespace SolidPatches
{
    [BepInPlugin(Id, "SolidPatches", "1.3.2")]
    [BepInDependency(ModCompatibility.Cosmetics, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.LateJoin, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.Upgrades, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.LevelScaling, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.SaveKeeper, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.RepoConfig, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.Scanner, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.FactorFixes, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.PingIt, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Vippy.ScalerCore", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "FoldingSolid.SolidPatches";
        internal static ManualLogSource Log;
        private PatchManager patches;
        private static BepInEx.Configuration.ConfigEntry<bool> verbose;

        internal static void LogVerbose(string message)
        {
            if (verbose?.Value == true) Log.LogInfo(message);
        }

        private void Awake()
        {
            Log = Logger;
            patches = new PatchManager();
            verbose = Config.Bind("Debug", "VerboseLogging", false, "Log guard triggers, ping cleanup and item repositioning.");
            patches.Install(new Configuration(Config), this);
        }

        private void OnDestroy() => patches?.Dispose();
    }
}
