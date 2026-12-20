using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SolidPatches.Core;
using UnityEngine;
using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Mods
{
    internal static class RepoScannerPatches
    {
        // Scanner calls CustomSetup synchronously. Track individual graphics, never the
        // target object: vanilla can display its own marker on the very same item.
        [ThreadStatic] private static bool scanning;
        private static readonly ConditionalWeakTable<ValuableDiscoverGraphic, object> markers = new();
        private static readonly object tag = new object();

        internal static void Install(PatchManager manager, Configuration options)
        {
            if (!options.FixFloatingScanNodes) return;
            var scanner = Find(Scanner, "1.4.3");
            if (scanner == null) return;
            manager.Try("FixFloatingScanNodes", hooks =>
            {
                var scan = Require(scanner.GetType("REPO_Scanner.Scanner", true), "Scan", typeof(void), true);
                var graphic = typeof(ValuableDiscoverGraphic);
                var setup = Require(graphic, "CustomSetup", typeof(void), false, typeof(ValuableDiscoverCustom));
                var update = Require(graphic, "Update", typeof(void), false);
                HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(RepoScannerPatches), name);

                hooks.Patch(update, transpiler: Hook(nameof(GuardProjection)));
                hooks.Patch(setup, postfix: Hook(nameof(TagMarker)));
                hooks.Patch(scan, prefix: Hook(nameof(BeginScan)), finalizer: Hook(nameof(EndScan)));
                return true;
            });
        }

        private static void BeginScan(out bool __state)
        {
            __state = scanning;
            scanning = true;
        }

        private static void EndScan(bool __state) => scanning = __state;

        private static void TagMarker(ValuableDiscoverGraphic __instance)
        {
            if (scanning) markers.GetValue(__instance, _ => tag);
        }

        private static bool ShouldHide(ValuableDiscoverGraphic graphic, Vector3[] corners, ref Rect rect)
        {
            if (!markers.TryGetValue(graphic, out _)) return false;
            if (corners == null || corners.Length < 8 || !Finite(rect.x) || !Finite(rect.y) ||
                !Finite(rect.width) || !Finite(rect.height) || rect.width > 2f || rect.height > 2f)
                return true;

            for (int i = 0; i < 8; i++)
            {
                var point = corners[i];
                if (point.z <= 0f || !Finite(point.z) || !Finite(point.x) || !Finite(point.y))
                    return true;
            }
            return false;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static IEnumerable<CodeInstruction> GuardProjection(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var graphic = typeof(ValuableDiscoverGraphic);
            var project = Require(graphic, "RendererBoundsInScreenSpace", typeof(Rect), false, typeof(Bounds));
            var corners = graphic.GetField("screenSpaceCorners", All);
            var visible = Require(typeof(SemiFunc), "OnScreen", typeof(bool), true,
                typeof(Vector3), typeof(float), typeof(float));
            int i = Enumerable.Range(0, code.Count).Single(n => Equals(code[n].operand, project));
            if (corners?.FieldType != typeof(Vector3[]) || corners.IsStatic || i < 4 || i + 3 >= code.Count ||
                !Equals(code[i - 4].operand, visible) ||
                (code[i - 3].opcode != OpCodes.Brfalse && code[i - 3].opcode != OpCodes.Brfalse_S) ||
                !(code[i - 3].operand is Label hidden) ||
                (code[i + 1].opcode != OpCodes.Stloc_S && code[i + 1].opcode != OpCodes.Stloc) ||
                (code[i + 2].opcode != OpCodes.Ldloca_S && code[i + 2].opcode != OpCodes.Ldloca) ||
                !Equals(code[i + 1].operand, code[i + 2].operand) ||
                !Equals(code[i + 3].operand, typeof(Rect).GetProperty(nameof(Rect.width)).GetMethod))
                throw new InvalidOperationException("Unrecognized discovery graphic projection.");

            // Reuse the existing off-screen path, including its fade, reset and lifetime logic.
            var address = code[i + 2];
            code.InsertRange(i + 2, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, corners),
                new CodeInstruction(address.opcode, address.operand),
                new CodeInstruction(OpCodes.Call, typeof(RepoScannerPatches).GetMethod(nameof(ShouldHide), All)),
                new CodeInstruction(OpCodes.Brtrue, hidden)
            });
            return code;
        }
    }
}
