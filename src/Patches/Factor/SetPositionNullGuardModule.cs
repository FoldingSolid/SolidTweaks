// Adapted from Factor’s ModpackFixes 1.3.0 (SetPositionNullGuardModule).
#nullable enable annotations
using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Factor;

internal static class SetPositionNullGuardModule
{
    private static ConfigEntry<bool>? _enabled;

    private static bool _loggedOnce;
    private static readonly FieldInfo? PhotonTransformViewField = AccessTools.Field(typeof(PhysGrabObject), "photonTransformView");

    internal static void Init(ConfigFile config, Harmony harmony)
    {
        _enabled = config.Bind("SetPositionNullGuard", "EnableSetPositionNullGuard", defaultValue: true, "Prevent NullReferenceException spam in PhysGrabObject.SetPositionLogic when a networked object lacks PhotonTransformView (e.g., hidden ItemBundles template prefabs).");
        if (PhotonTransformViewField?.FieldType != typeof(PhotonTransformView))
            throw new MissingFieldException("PhysGrabObject.photonTransformView");
        var target = Require(typeof(PhysGrabObject), "SetPositionLogic", typeof(void), false, typeof(Vector3), typeof(Quaternion));
        harmony.Patch(target, prefix: new HarmonyMethod(typeof(SetPositionNullGuardModule), nameof(SetPositionLogicPrefix))
        {
            priority = Priority.First
        });
    }

    private static bool SetPositionLogicPrefix(PhysGrabObject __instance, Vector3 __0, Quaternion __1)
    {
        ConfigEntry<bool> enabled = _enabled;
        if (enabled == null || !enabled.Value || __instance == null || !SemiFunc.IsMultiplayer())
        {
            return true;
        }
        if (PhotonTransformViewField?.GetValue(__instance) as PhotonTransformView != null)
        {
            return true;
        }
        if (__instance.gameObject.scene.buildIndex != -1)
        {
            __instance.transform.position = __0;
            __instance.transform.rotation = __1;
            if (__instance.rb != null)
            {
                __instance.rb.position = __0;
                __instance.rb.rotation = __1;
            }
        }
        if (!_loggedOnce)
        {
            _loggedOnce = true;
            Plugin.LogVerbose($"[SetPositionNullGuard] Guarded null PhotonTransformView in PhysGrabObject.SetPositionLogic on '{__instance.name}' (sceneBuildIndex={__instance.gameObject.scene.buildIndex}).");
        }
        return false;
    }
}
