using HarmonyLib;
using SolidPatches.Core;
using UnityEngine;
using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Mods
{
    internal static class LevelScalingPatches
    {
        internal static void Install(PatchManager manager, Configuration options)
        {
            if (!options.SlideLevelScalingButton) return;
            var mod = Find(LevelScaling, "2.1.1");
            if (mod == null) return;

            manager.Try("SlideLevelScalingButton", hooks =>
            {
                var menus = mod.GetType("LevelScaling.Menu.MenusManager", true);
                var start = Require(menus, "Start", typeof(void), true, typeof(MenuPageMain));
                hooks.Patch(start,
                    prefix: new HarmonyMethod(typeof(LevelScalingPatches), nameof(BeforeCreate)),
                    postfix: new HarmonyMethod(typeof(LevelScalingPatches), nameof(AfterCreate)));
                return true;
            });
        }

        // MenuLib appends the main button directly to the page during MenusManager.Start.
        private static void BeforeCreate(MenuPageMain __0, out int __state)
        {
            __state = __0 ? __0.transform.childCount : -1;
        }

        private static void AfterCreate(MenuPageMain __0, int __state)
        {
            if (!__0 || __state < 0) return;
            var left = __0.rectTransformLeft;
            // Vanilla adds this input blocker only during the first opening.
            if (!left || !left.parent || !left.GetComponent<CanvasGroup>()) return;

            var page = __0.transform;
            for (int i = __state; i < page.childCount; i++)
            {
                var button = page.GetChild(i);
                if (button.name != "Button - Level Scaling") continue;

                // The panel settles at local X = 0. Keep the original resting position
                // even if vanilla has already moved the panel offscreen.
                var displacement = left.parent.TransformVector(Vector3.right * left.localPosition.x);
                var restingPosition = button.position;
                button.SetParent(left, worldPositionStays: true);
                button.position = restingPosition + displacement;
                Plugin.LogVerbose("Attached the Level Scaling button to the left main menu intro panel.");
                return;
            }
        }
    }
}
