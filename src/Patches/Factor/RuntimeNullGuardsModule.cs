// Adapted from Factor’s ModpackFixes 1.3.0 (RuntimeNullGuardsModule).
#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Factor;

internal static class RuntimeNullGuardsModule
{
    private static ConfigEntry<bool>? _enabled;
    private static ConfigEntry<bool>? _guardValueScreen;
    private static ConfigEntry<bool>? _guardAlchemyCauldron;
    private static ConfigEntry<bool>? _guardPlayerTumble;
    private static ConfigEntry<bool>? _guardPlayerEyes;
    private static readonly AccessTools.FieldRef<ValueScreen, int>? ValuePreviousRef = TryFieldRef<ValueScreen, int>("valuePrevious");
    private static readonly AccessTools.FieldRef<ValueScreen, int>? ValueCurrentRef = TryFieldRef<ValueScreen, int>("valueCurrent");
    private static readonly AccessTools.FieldRef<ValueScreen, float>? UpdateEffectTimerRef = TryFieldRef<ValueScreen, float>("updateEffectTimer");
    private static readonly AccessTools.FieldRef<ValueScreen, bool>? ValueDecreasedRef = TryFieldRef<ValueScreen, bool>("valueDecreased");
    private static readonly AccessTools.FieldRef<PlayerTumble, Rigidbody>? TumbleRbRef = TryFieldRef<PlayerTumble, Rigidbody>("rb");
    private static readonly AccessTools.FieldRef<PlayerTumble, PhysGrabObject>? TumblePgoRef = TryFieldRef<PlayerTumble, PhysGrabObject>("physGrabObject");
    private static readonly AccessTools.FieldRef<PlayerEyes, PlayerAvatar>? EyesPlayerAvatarRef = TryFieldRef<PlayerEyes, PlayerAvatar>("playerAvatar");
    private static readonly AccessTools.FieldRef<PlayerEyes, PlayerAvatarVisuals>? EyesVisualsRef = TryFieldRef<PlayerEyes, PlayerAvatarVisuals>("playerAvatarVisuals");
    private static readonly AccessTools.FieldRef<PlayerEyes, bool>? EyesHasPlayerRigRef = TryFieldRef<PlayerEyes, bool>("hasPlayerRig");

    private static readonly HashSet<string> LoggedGuards = new HashSet<string>(StringComparer.Ordinal);

    internal static void Init(ConfigFile config, Harmony harmony)
    {
        _enabled = config.Bind("RuntimeNullGuards", "EnableRuntimeNullGuards", defaultValue: true, "Master switch for non-invasive null-safety guards preventing recurring runtime NRE spam.");
        _guardValueScreen = config.Bind("RuntimeNullGuards", "GuardValueScreenUpdateValue", defaultValue: true, "Guard ValueScreen.UpdateValue against missing TMP displayText or audio references (e.g., CartDisplayCompat / modded carts).");
        _guardAlchemyCauldron = config.Bind("RuntimeNullGuards", "GuardAlchemyCauldronGetRecipe", defaultValue: true, "Guard REPOAlchemy.Cauldron.GetRecipe against null activeRecipe or destroyed cart/ingredient references.");
        _guardPlayerTumble = config.Bind("RuntimeNullGuards", "GuardPlayerTumbleFixedUpdate", defaultValue: true, "Guard PlayerTumble.FixedUpdate against uninitialized or torn-down player/physics references.");
        _guardPlayerEyes = config.Bind("RuntimeNullGuards", "GuardPlayerEyesLookAtTransform", defaultValue: true, "Guard PlayerEyes.LookAtTransform against missing rig, lookAt, or grabber references.");
        void Guard(MethodInfo target, string prefix, string finalizer)
        {
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(RuntimeNullGuardsModule), prefix),
                finalizer: new HarmonyMethod(typeof(RuntimeNullGuardsModule), finalizer));
        }

        Guard(Require(typeof(ValueScreen), "UpdateValue", typeof(void), false, typeof(int)),
            nameof(ValueScreenUpdateValuePrefix), nameof(ValueScreenFinalizer));
        Guard(Require(typeof(PlayerTumble), "FixedUpdate", typeof(void), false),
            nameof(PlayerTumbleFixedUpdatePrefix), nameof(PlayerTumbleFinalizer));
        Guard(Require(typeof(PlayerEyes), "LookAtTransform", typeof(void), false, typeof(Transform), typeof(bool)),
            nameof(PlayerEyesLookAtTransformPrefix), nameof(PlayerEyesFinalizer));

        var cauldron = OptionalType("REPOAlchemy.Cauldron");
        if (cauldron != null)
        {
            var recipe = AccessTools.Method(cauldron, "GetRecipe");
            if (recipe != null && !recipe.IsStatic)
                Guard(recipe, nameof(CauldronGetRecipePrefix), nameof(CauldronGetRecipeFinalizer));
        }
    }
    private static AccessTools.FieldRef<TTarget, TField>? TryFieldRef<TTarget, TField>(string fieldName) where TTarget : class
    {
        try
        {
            return AccessTools.FieldRefAccess<TTarget, TField>(fieldName);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[RuntimeNullGuards] Failed to bind " + typeof(TTarget).Name + "." + fieldName + ": " + ex.Message);
            return null;
        }
    }

    private static void LogOnce(string key, string detail)
    {
        if (LoggedGuards.Add(key))
        {
            Plugin.LogVerbose("[RuntimeNullGuards] " + key + ": " + detail);
        }
    }

    private static void WarnOnce(string target, Exception error)
    {
        if (LoggedGuards.Add(target + ".FinalizerNRE"))
            Plugin.Log.LogWarning($"[RuntimeNullGuards] Suppressed a null reference in {target}. Further occurrences will be silenced. {error}");
    }

    private static bool IsActive(ConfigEntry<bool>? moduleToggle)
    {
        ConfigEntry<bool> enabled = _enabled;
        if (enabled != null && enabled.Value)
        {
            return moduleToggle?.Value ?? false;
        }
        return false;
    }

    private static bool ValueScreenUpdateValuePrefix(ValueScreen __instance, int __0)
    {
        int newValue = __0;
        if (!IsActive(_guardValueScreen))
        {
            return true;
        }
        if (__instance == null)
        {
            LogOnce("ValueScreen.NullInstance", "Skipped UpdateValue on null ValueScreen.");
            return false;
        }
        bool missingSound = (ValueCurrentRef != null && newValue > ValueCurrentRef(__instance) && __instance.soundValueIncrease == null) || (ValueCurrentRef != null && newValue < ValueCurrentRef(__instance) && __instance.soundValueDecrease == null);
        if (__instance.displayText == null || missingSound)
        {
            if (ValuePreviousRef != null && ValueCurrentRef != null)
            {
                int previous = ValueCurrentRef(__instance);
                ValuePreviousRef(__instance) = previous;
                ValueCurrentRef(__instance) = newValue;
                if (previous != newValue)
                {
                    if (UpdateEffectTimerRef != null)
                    {
                        UpdateEffectTimerRef(__instance) = 0.3f;
                    }
                    if (ValueDecreasedRef != null)
                    {
                        ValueDecreasedRef(__instance) = newValue <= previous;
                    }
                }
            }
            LogOnce("ValueScreen.MissingDisplayOrSound", "Guarded ValueScreen '" + __instance.name + "' with missing displayText or sound.");
            return false;
        }
        return true;
    }

    private static Exception? ValueScreenFinalizer(Exception? __exception)
    {
        if (__exception is NullReferenceException && IsActive(_guardValueScreen))
        {
            WarnOnce("ValueScreen", __exception);
            return null;
        }
        return __exception;
    }

    private static bool CauldronGetRecipePrefix(object __instance)
    {
        if (!IsActive(_guardAlchemyCauldron))
        {
            return true;
        }
        if (__instance == null || (__instance is UnityEngine.Object obj && obj == null))
        {
            LogOnce("Cauldron.NullInstance", "Skipped GetRecipe on destroyed/null Cauldron.");
            return false;
        }
        return true;
    }

    private static Exception? CauldronGetRecipeFinalizer(Exception? __exception)
    {
        if (__exception is NullReferenceException && IsActive(_guardAlchemyCauldron))
        {
            WarnOnce("Cauldron", __exception);
            return null;
        }
        return __exception;
    }

    private static bool PlayerTumbleFixedUpdatePrefix(PlayerTumble __instance)
    {
        if (!IsActive(_guardPlayerTumble))
        {
            return true;
        }
        if (__instance == null)
        {
            LogOnce("PlayerTumble.NullInstance", "Skipped FixedUpdate on null PlayerTumble.");
            return false;
        }
        if (__instance.playerAvatar == null || __instance.playerAvatar.playerHealth == null)
        {
            LogOnce("PlayerTumble.MissingAvatarOrHealth", "Skipped FixedUpdate on '" + __instance.name + "' with missing playerAvatar/playerHealth.");
            return false;
        }
        if (TumbleRbRef != null && TumbleRbRef(__instance) == null)
        {
            LogOnce("PlayerTumble.MissingRigidbody", "Skipped FixedUpdate on '" + __instance.name + "' with missing Rigidbody.");
            return false;
        }
        if (TumblePgoRef != null)
        {
            PhysGrabObject physGrabObject = TumblePgoRef(__instance);
            if (physGrabObject == null || physGrabObject.playerGrabbing == null)
            {
                LogOnce("PlayerTumble.MissingPgo", "Skipped FixedUpdate on '" + __instance.name + "' with missing PhysGrabObject/playerGrabbing.");
                return false;
            }
        }
        return true;
    }

    private static Exception? PlayerTumbleFinalizer(Exception? __exception)
    {
        if (__exception is NullReferenceException && IsActive(_guardPlayerTumble))
        {
            WarnOnce("PlayerTumble", __exception);
            return null;
        }
        return __exception;
    }

    private static bool PlayerEyesLookAtTransformPrefix(PlayerEyes __instance)
    {
        if (!IsActive(_guardPlayerEyes))
        {
            return true;
        }
        if (__instance == null || __instance.lookAt == null || __instance.targetIdle == null)
        {
            LogOnce("PlayerEyes.MissingLookTarget", "Skipped LookAtTransform with missing lookAt/targetIdle.");
            return false;
        }
        if (EyesHasPlayerRigRef != null && EyesHasPlayerRigRef(__instance))
        {
            PlayerAvatar playerAvatar = ((EyesPlayerAvatarRef != null) ? EyesPlayerAvatarRef(__instance) : null);
            if (((EyesVisualsRef != null) ? EyesVisualsRef(__instance) : null) == null || playerAvatar == null || playerAvatar.physGrabber == null)
            {
                LogOnce("PlayerEyes.MissingRigRefs", "Skipped LookAtTransform on '" + __instance.name + "' with missing avatar/visuals/physGrabber.");
                return false;
            }
        }
        return true;
    }

    private static Exception? PlayerEyesFinalizer(Exception? __exception)
    {
        if (__exception is NullReferenceException && IsActive(_guardPlayerEyes))
        {
            WarnOnce("PlayerEyes", __exception);
            return null;
        }
        return __exception;
    }
}
