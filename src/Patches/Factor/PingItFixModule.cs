// Adapted from Factor’s ModpackFixes 1.3.0 (PingItFixModule).
#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;

using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Factor;

internal static class PingItFixModule
{
    private struct PingLabelUpdateState
    {
        public bool Modified;

        public float OriginalLookAngle;

        public float PrevTypeProgress;
    }
    private static ConfigEntry<bool>? _fixShrunkBounds;
    private static ConfigEntry<bool>? _fixCarriedFlicker;
    private static ConfigEntry<float>? _lookConeGraceSeconds;
    private static ConfigEntry<float>? _carriedLookAngle;
    private static Type? _scaleControllerType;
    private static PropertyInfo? _scaleIsScaledProp;

    private static readonly Dictionary<int, float> LastLookedAtUnscaledTime = new Dictionary<int, float>();

    internal static void Init(ConfigFile config, Harmony harmony)
    {
        _fixShrunkBounds = config.Bind("PingItFix", "FixShrunkBounds", defaultValue: true, "Prevent PingIt from attaching oversized bounds proxies to shrunk/scaled items and clamp oversized discover brackets.");
        _fixCarriedFlicker = config.Bind("PingItFix", "FixCarriedFlicker", defaultValue: true, "Stop carried/held pinged items from flickering and re-typing their ping info label while moving.");
        _lookConeGraceSeconds = config.Bind("PingItFix", "LookConeGraceSeconds", 0.45f, new ConfigDescription("Hysteresis grace window (seconds) before a brief look-away clears a typed PingLabel.", new AcceptableValueRange<float>(0f, 2f)));
        _carriedLookAngle = config.Bind("PingItFix", "CarriedLookAngle", 45f, new ConfigDescription("Effective look cone half-angle (degrees) for an item currently grabbed by the local player.", new AcceptableValueRange<float>(5f, 180f)));
        var ping = OptionalType("PingIt.PingIt") ?? throw new TypeLoadException("PingIt.PingIt");
        var label = OptionalType("PingIt.PingLabel") ?? throw new TypeLoadException("PingIt.PingLabel");
        HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(PingItFixModule), name);
        void CheckField(string name, Type type)
        {
            if (label.GetField(name, All)?.FieldType != type) throw new MissingFieldException(label.FullName, name);
        }
        CheckField("_target", typeof(PhysGrabObject));
        CheckField("_lookAngle", typeof(float));
        CheckField("_typeProgress", typeof(float));
        CheckField("_text", typeof(TextMeshProUGUI));
        CheckField("_fullText", typeof(string));

        _scaleControllerType = OptionalType("ScalerCore.ScaleController");
        if (_scaleControllerType != null)
        {
            _scaleIsScaledProp = AccessTools.Property(_scaleControllerType, "IsScaled");
            var apply = AccessTools.Method(_scaleControllerType, "ApplyScale");
            if (apply != null && !apply.IsStatic && typeof(MonoBehaviour).IsAssignableFrom(_scaleControllerType))
                harmony.Patch(apply, postfix: Hook(nameof(ScaleApplyPostfix)));
        }
        foreach (string name in new[] { "AttachValuableBoundsProxy", "AttachBoundsProxy" })
            harmony.Patch(Require(ping, name, typeof(void), true, typeof(PhysGrabObject)),
                prefix: Hook(nameof(AttachBoundsProxyPrefix)));
        harmony.Patch(Require(ping, "BuildBoundsProxy", typeof(void), true, typeof(PhysGrabObject), typeof(Vector3), typeof(Vector3)),
            prefix: Hook(nameof(BuildBoundsProxyPrefix)));
        harmony.Patch(Require(label, "Update", typeof(void), false),
            prefix: Hook(nameof(PingLabelUpdatePrefix)), postfix: Hook(nameof(PingLabelUpdatePostfix)));
        harmony.Patch(Require(label, "OnDestroy", typeof(void), false), postfix: Hook(nameof(PingLabelDestroyPostfix)));
        harmony.Patch(Require(typeof(ValuableDiscoverGraphic), "Update", typeof(void), false),
            prefix: Hook(nameof(DiscoverUpdatePrefix)));
    }

    private static bool AttachBoundsProxyPrefix(PhysGrabObject? __0)
    {
        var physGrab = __0;
        ConfigEntry<bool> fixShrunkBounds = _fixShrunkBounds;
        if (fixShrunkBounds == null || !fixShrunkBounds.Value || physGrab == null)
        {
            return true;
        }
        if (IsObjectScaled(physGrab))
        {
            DestroyPingProxyChildren(physGrab.transform);
            Plugin.LogVerbose("PingItFix: skipped oversized bounds proxy on scaled object '" + physGrab.name + "'.");
            return false;
        }
        return true;
    }

    private static bool BuildBoundsProxyPrefix(PhysGrabObject? __0, Vector3 __1, ref Vector3 __2)
    {
        var physGrab = __0;
        var worldCenter = __1;
        ref Vector3 worldSize = ref __2;
        ConfigEntry<bool> fixShrunkBounds = _fixShrunkBounds;
        if (fixShrunkBounds == null || !fixShrunkBounds.Value || physGrab == null)
        {
            return true;
        }
        Vector3 lossyScale = physGrab.transform.lossyScale;
        if (IsObjectScaled(physGrab) || Mathf.Abs(lossyScale.x) < 0.05f || Mathf.Abs(lossyScale.y) < 0.05f || Mathf.Abs(lossyScale.z) < 0.05f)
        {
            DestroyPingProxyChildren(physGrab.transform);
            return false;
        }
        if (!IsFinite(worldCenter) || !IsFinite(worldSize))
        {
            return false;
        }
        worldSize = new Vector3(Mathf.Clamp(worldSize.x, 0.05f, 3.5f), Mathf.Clamp(worldSize.y, 0.05f, 3.5f), Mathf.Clamp(worldSize.z, 0.05f, 3.5f));
        return true;
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);

    private static void ScaleApplyPostfix(MonoBehaviour __instance)
    {
        ConfigEntry<bool> fixShrunkBounds = _fixShrunkBounds;
        if (fixShrunkBounds != null && fixShrunkBounds.Value && !(__instance == null))
        {
            DestroyPingProxyChildren(__instance.transform);
        }
    }

    private static void DiscoverUpdatePrefix(ValuableDiscoverGraphic __instance)
    {
        ConfigEntry<bool> fixShrunkBounds = _fixShrunkBounds;
        if (fixShrunkBounds != null && fixShrunkBounds.Value && !(__instance == null) && !(__instance.target == null) && IsObjectScaled(__instance.target))
        {
            DestroyPingProxyChildren(__instance.target.transform);
        }
    }

    // PingLabel has private fields beginning with '_'. Harmony adds three more underscores.
    private static void PingLabelUpdatePrefix(PhysGrabObject ____target, ref float ____lookAngle,
        float ____typeProgress, out PingLabelUpdateState __state)
    {
        __state = default;
        if (_fixCarriedFlicker?.Value != true || !____target) return;
        __state.Modified = true;
        __state.OriginalLookAngle = ____lookAngle;
        __state.PrevTypeProgress = ____typeProgress;
        if (IsHeldByLocalPlayer(____target))
            ____lookAngle = Mathf.Max(____lookAngle, _carriedLookAngle.Value);
    }

    private static void PingLabelUpdatePostfix(MonoBehaviour __instance, PingLabelUpdateState __state,
        ref float ____lookAngle, ref float ____typeProgress, TextMeshProUGUI ____text, string ____fullText)
    {
        if (!__state.Modified || !__instance) return;
        ____lookAngle = __state.OriginalLookAngle;
        int id = __instance.GetInstanceID();
        float now = Time.unscaledTime;
        if (____typeProgress > 0.01f)
        {
            LastLookedAtUnscaledTime[id] = now;
            return;
        }
        float grace = _lookConeGraceSeconds.Value;
        if (grace <= 0.001f || __state.PrevTypeProgress <= 0.01f ||
            !LastLookedAtUnscaledTime.TryGetValue(id, out float last) || now - last > grace) return;

        ____typeProgress = __state.PrevTypeProgress;
        if (____text && !string.IsNullOrEmpty(____fullText))
        {
            ____text.text = ____fullText;
            ____text.maxVisibleCharacters = Mathf.Max(1, (int)____typeProgress);
        }
    }

    private static void PingLabelDestroyPostfix(MonoBehaviour __instance)
    {
        if (__instance != null)
        {
            LastLookedAtUnscaledTime.Remove(__instance.GetInstanceID());
        }
    }

    private static bool IsHeldByLocalPlayer(PhysGrabObject target)
    {
        if (target.playerGrabbing == null || target.playerGrabbing.Count == 0)
        {
            return false;
        }
        foreach (PhysGrabber item in target.playerGrabbing)
        {
            if (item != null && item.isLocal)
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsObjectScaled(PhysGrabObject obj)
    {
        if (_scaleControllerType != null && obj.GetComponent(_scaleControllerType) is Component controller &&
            _scaleIsScaledProp?.GetValue(controller) is true) return true;
        Vector3 scale = obj.transform.localScale;
        return Mathf.Abs(scale.x - 1f) > 0.08f || Mathf.Abs(scale.y - 1f) > 0.08f || Mathf.Abs(scale.z - 1f) > 0.08f;
    }

    private static void DestroyPingProxyChildren(Transform root)
    {
        for (int num = root.childCount - 1; num >= 0; num--)
        {
            Transform child = root.GetChild(num);
            if (child != null && child.name == "PingIt_BoundsProxy")
            {
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }
    }
}
