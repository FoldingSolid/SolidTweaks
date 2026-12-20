using System;
using System.Collections.Generic;
using HarmonyLib;
using SolidPatches.Core;
using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Mods
{
    internal static class LateJoinPlusPatches
    {
        private static Func<string, string> untagged;
        private static Action<string, Dictionary<string, int>> trim;

        internal static void Install(PatchManager manager, Configuration options)
        {
            var assembly = Find(LateJoin, "1.2.2");
            if (assembly == null) return;
            if (options.PlainName) manager.Try("PlainLobbyName", hooks =>
            {
                var names = assembly.GetType("LateJoinPlus.Lobby.RoomNamePrefix", true);
                var tagged = Require(names, "Tagged", typeof(string), true, typeof(string));
                var plain = Require(names, "Untagged", typeof(string), true, typeof(string));
                untagged = (Func<string, string>)plain.CreateDelegate(typeof(Func<string, string>));
                hooks.Patch(tagged, prefix: new HarmonyMethod(typeof(LateJoinPlusPatches), nameof(Plain)));
                return true;
            });

            if (!options.Rejoin) return;
            var upgrades = Find(Upgrades, "1.7.0");
            if (upgrades == null) return;
            manager.Try("SharedUpgradesRejoin", hooks =>
            {
                var legacy = assembly.GetType("LateJoinPlus.Patches.Late.SharedUpgradesRejoinLevels", true);
                // The user's edited DLL already supplies a snapshot postfix.
                if (legacy.GetMethod("Postfix", All) != null) return false;
                var map = typeof(Dictionary<string, int>);
                var prefix = Require(legacy, "Prefix", typeof(void), true, typeof(string), map);
                if (prefix.GetParameters()[1].Name != "teamSnapshot")
                    throw new InvalidOperationException("Unrecognized legacy rejoin prefix.");
                var prepare = Require(legacy, "Prepare", typeof(bool), true);
                var admin = assembly.GetType("LateJoinPlus.Moderation.AdminRun", true);
                var filter = Require(admin, "TrimTeamSnapshot", typeof(void), true, typeof(string), map);
                trim = (Action<string, Dictionary<string, int>>)filter.CreateDelegate(typeof(Action<string, Dictionary<string, int>>));
                var snapshots = upgrades.GetType("SharedUpgradesPlus.Services.SnapshotService", true);
                var snapshot = Require(snapshots, "SnapshotTeamMaxLevels", map, true, typeof(string), typeof(bool));

                // Install the replacement first. LateJoinPlus runs its optional patch groups after Awake.
                hooks.Patch(snapshot, postfix: new HarmonyMethod(typeof(LateJoinPlusPatches), nameof(Filter)));
                hooks.Patch(prepare, prefix: new HarmonyMethod(typeof(LateJoinPlusPatches), nameof(SkipLegacy)));
                return true;
            });
        }

        private static bool Plain(string __0, ref string __result)
        {
            __result = untagged(__0);
            return false;
        }

        private static bool SkipLegacy(ref bool __result)
        {
            __result = false;
            return false;
        }

        private static void Filter(string __0, Dictionary<string, int> __result)
        {
            if (__result != null) trim(__0, __result);
        }
    }
}
