using System;
using System.Reflection;
using BepInEx.Bootstrap;

namespace SolidPatches.Core
{
    internal static class ModCompatibility
    {
        internal const string Scanner = "Kistras-Scanner";
        internal const string Cosmetics = "zyhloh.bettercosmetics";
        internal const string LateJoin = "ricketywrecked.repo.latejoinplus";
        internal const string Upgrades = "Vippy.SharedUpgradesPlus";

        internal static Assembly Find(string guid, string version)
        {
            if (!Chainloader.PluginInfos.TryGetValue(guid, out var info) || !info.Instance)
            {
                Plugin.Log.LogInfo($"Skipping absent plugin {guid}.");
                return null;
            }
            var actual = info.Metadata.Version;
            if (actual != new System.Version(version) && actual != new System.Version(version + ".0"))
            {
                Plugin.Log.LogWarning($"Skipping {guid} {actual}. Supported version is {version}.");
                return null;
            }
            return info.Instance.GetType().Assembly;
        }

        internal const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        internal static MethodInfo Require(Type type, string name, Type result, bool isStatic, params Type[] args)
        {
            var method = type.GetMethod(name, All, null, args, null);
            if (method == null || method.IsStatic != isStatic || method.ReturnType != result)
                throw new MissingMethodException(type.FullName, name);
            return method;
        }
    }
}
