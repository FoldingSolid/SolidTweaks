using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using SolidPatches.Core;
using UnityEngine;
using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Mods
{
    internal static class BetterCosmeticsPatches
    {
        private static FieldInfo quitting;
        private static int limit;

        internal static void Install(PatchManager manager, Configuration options)
        {
            var assembly = Find(Cosmetics, "1.1.0");
            if (assembly == null) return;
            Type Display() => assembly.GetType("BetterCosmetics.TokenDisplay", true);
            if (options.Center) manager.Try("TokenDisplay", hooks =>
            {
                var type = Display();
                if (type.GetField("_rootRt", All)?.FieldType != typeof(RectTransform) ||
                    type.GetField("_rootGroup", All)?.FieldType != typeof(CanvasGroup))
                    throw new MissingFieldException("Token display layout has changed.");
                var slide = Require(type, "FollowMenuSlide", typeof(void), false);
                hooks.Patch(slide, prefix: new HarmonyMethod(typeof(BetterCosmeticsPatches), nameof(Position)));
                return true;
            });
            if (options.Cleanup) manager.Try("TokenCleanup", hooks =>
            {
                quitting = typeof(CosmeticTokenUIElement).GetField("quitting", All);
                if (quitting?.FieldType != typeof(bool) || quitting.IsStatic)
                    throw new MissingFieldException("CosmeticTokenUIElement.quitting");
                var spawn = Require(Display(), "SpawnCoin", typeof(CosmeticTokenUIElement), false,
                    typeof(Transform), typeof(SemiFunc.Rarity), typeof(int), typeof(CosmeticTokenUIElement));
                hooks.Patch(spawn, postfix: new HarmonyMethod(typeof(BetterCosmeticsPatches), nameof(MarkDisplayCoin)));
                return true;
            });
            if (options.Stack) manager.Try("VisibleCoins", hooks =>
            {
                limit = options.Limit;
                var type = Display();
                var slot = type.GetNestedType("Slot", BindingFlags.Public | BindingFlags.NonPublic);
                var stack = Require(type, "ApplyVisibleStack", typeof(void), false, slot, typeof(int));
                hooks.Patch(stack, transpiler: new HarmonyMethod(typeof(BetterCosmeticsPatches), nameof(ChangeLimit)));
                return true;
            });
        }

        // Four underscores: Harmony's field injection marker plus the field's own underscore.
        private static bool Position(RectTransform ____rootRt, CanvasGroup ____rootGroup)
        {
            var menu = MenuPageMain.instance;
            if (!menu || !menu.rectTransformRight || !____rootRt || !____rootGroup) return true;
            var canvas = ____rootRt.GetComponentInParent<Canvas>();
            if (!canvas || !(canvas.rootCanvas.transform is RectTransform screen)) return true;

            float progress = Mathf.Clamp01(1f - menu.rectTransformRight.localPosition.x / 600f);
            var bottom = new Vector2(0.5f, 0f);
            if (____rootRt.anchorMin != bottom) ____rootRt.anchorMin = bottom;
            if (____rootRt.anchorMax != bottom) ____rootRt.anchorMax = bottom;
            if (____rootRt.pivot != bottom) ____rootRt.pivot = bottom;
            var bounds = screen.rect;
            ____rootGroup.alpha = progress;
            ____rootRt.position = screen.TransformPoint(new Vector3(bounds.center.x,
                bounds.yMin + 16f - (1f - progress) * 100f, 0f));
            return false;
        }

        private static void MarkDisplayCoin(CosmeticTokenUIElement __result)
        {
            // Better Cosmetics plays its own break effect. Only its clones should skip OnDestroy's effect.
            if (__result) quitting.SetValue(__result, true);
        }

        private static IEnumerable<CodeInstruction> ChangeLimit(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var clamp = typeof(Mathf).GetMethod("Clamp", new[] { typeof(int), typeof(int), typeof(int) });
            int call = Enumerable.Range(3, code.Count - 3).Single(i =>
                code[i].opcode == OpCodes.Call && Equals(code[i].operand, clamp) &&
                code[i - 3].opcode == OpCodes.Ldarg_2 && code[i - 2].LoadsConstant(1) &&
                (code[i - 1].LoadsConstant(3) || code[i - 1].LoadsConstant(5)));
            code[call - 1].opcode = OpCodes.Ldc_I4;
            code[call - 1].operand = limit;
            return code;
        }
    }
}
