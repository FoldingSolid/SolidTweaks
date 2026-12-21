using System;
using System.Collections.Generic;
using HarmonyLib;
using SolidPatches.Patches.Mods;
using SolidPatches.Patches.Factor;

namespace SolidPatches.Core
{
    internal sealed class PatchManager : IDisposable
    {
        private readonly List<Harmony> installed = new List<Harmony>();

        internal void Install(Configuration config, Plugin plugin)
        {
            BetterCosmeticsPatches.Install(this, config);
            LateJoinPlusPatches.Install(this, config);
            RepoScannerPatches.Install(this, config, plugin.Config);
            LevelScalingPatches.Install(this, config);
            SaveKeeperPatches.Install(this, plugin.Config);
            RepoConfigPatches.Install(this, plugin.Config);
            if (ModCompatibility.Loaded(ModCompatibility.FactorFixes))
                Plugin.Log.LogInfo("ModpackFixes loaded. Leaving its four shared modules to the original plugin.");
            else
            {
                var file = plugin.Config;
                if (ModCompatibility.Loaded(ModCompatibility.PingIt))
                    Try("PingItFix", h => { PingItFixModule.Init(file, h); return true; });
                Try("SetPositionNullGuard", h => { SetPositionNullGuardModule.Init(file, h); return true; });
                Try("RuntimeNullGuards", h => { RuntimeNullGuardsModule.Init(file, h); return true; });
                Try("SpawnUnclipFix", h => { ValuableSpawnUnclipModule.Init(file, h, plugin); return true; });
            }
            Plugin.Log.LogInfo($"SolidPatches ready. {installed.Count} patch groups installed.");
        }

        // Each feature owns its hooks so a partial install can be rolled back independently.
        internal void Try(string name, Func<Harmony, bool> install)
        {
            var hooks = new Harmony(Plugin.Id + "." + name);
            try
            {
                if (!install(hooks))
                {
                    Plugin.Log.LogInfo($"Skipped {name} (already handled by the target).");
                    return;
                }
                installed.Add(hooks);
                Plugin.Log.LogInfo($"Installed {name}.");
            }
            catch (Exception ex)
            {
                Remove(hooks);
                Plugin.Log.LogWarning($"Skipped {name}. {ex}");
            }
        }

        private static void Remove(Harmony hooks)
        {
            try { hooks.UnpatchSelf(); }
            catch (Exception ex) { Plugin.Log.LogWarning($"Could not remove {hooks.Id}. {ex.Message}"); }
        }

        public void Dispose()
        {
            foreach (var hooks in installed) Remove(hooks);
            ScannerHudPatches.Cleanup();
            installed.Clear();
        }
    }
}
