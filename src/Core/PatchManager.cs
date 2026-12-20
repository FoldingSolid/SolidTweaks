using System;
using System.Collections.Generic;
using HarmonyLib;
using SolidPatches.Patches.Mods;

namespace SolidPatches.Core
{
    internal sealed class PatchManager : IDisposable
    {
        private readonly List<Harmony> installed = new List<Harmony>();

        internal void Install(Configuration config)
        {
            BetterCosmeticsPatches.Install(this, config);
            LateJoinPlusPatches.Install(this, config);
            RepoScannerPatches.Install(this, config);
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
            installed.Clear();
        }
    }
}
