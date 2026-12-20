using BepInEx;
using BepInEx.Logging;
using SolidPatches.Core;

namespace SolidPatches
{
    [BepInPlugin(Id, "SolidPatches", "1.0.0")]
    [BepInDependency(ModCompatibility.Cosmetics, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.LateJoin, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.Upgrades, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModCompatibility.Scanner, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "FoldingSolid.SolidPatches";
        internal static ManualLogSource Log;
        private PatchManager patches;

        private void Awake()
        {
            Log = Logger;
            patches = new PatchManager();
            patches.Install(new Configuration(Config));
        }

        private void OnDestroy() => patches?.Dispose();
    }
}
