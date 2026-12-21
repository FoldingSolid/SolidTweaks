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
        private static readonly ConditionalWeakTable<ValuableDiscoverGraphic, Marker> markers = new();

        internal static void Install(PatchManager manager, Configuration options, BepInEx.Configuration.ConfigFile file)
        {
            // The HUD and projection guard can be used independently.
            var scanner = Find(Scanner, "1.4.3");
            if (scanner == null) return;
            ScannerHudPatches.Install(manager, scanner, file);
            bool fit = file.Bind("REPO Scanner", "FitMarkerBackground", true,
                "Keep the translucent scan fill within the animated corner brackets.").Value;
            if (!fit && !options.FixFloatingScanNodes) return;
            manager.Try("ScannerMarkers", hooks =>
            {
                var scan = Require(scanner.GetType("REPO_Scanner.Scanner", true), "Scan", typeof(void), true);
                var graphic = typeof(ValuableDiscoverGraphic);
                var setup = Require(graphic, "CustomSetup", typeof(void), false, typeof(ValuableDiscoverCustom));
                var update = Require(graphic, "Update", typeof(void), false);
                HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(RepoScannerPatches), name);

                if (fit) hooks.Patch(update, postfix: Hook(nameof(FitBackground)));
                hooks.Patch(setup, postfix: Hook(nameof(TagMarker)));
                hooks.Patch(scan, prefix: Hook(nameof(BeginScan)), finalizer: Hook(nameof(EndScan)));
                return true;
            });
            if (options.FixFloatingScanNodes)
                manager.Try("FixFloatingScanNodes", hooks =>
                {
                    var update = Require(typeof(ValuableDiscoverGraphic), "Update", typeof(void), false);
                    hooks.Patch(update, transpiler: new HarmonyMethod(typeof(RepoScannerPatches), nameof(GuardProjection)));
                    return true;
                });
        }

        // A corner's pivot can be at the inner tip of the L. Cache the actual
        // UI rectangles once, including child images on composite brackets.
        private sealed class Marker
        {
            internal RectTransform[] Parts;

            internal void CacheParts(ValuableDiscoverGraphic graphic)
            {
                var parts = new List<RectTransform>(4);
                void Add(RectTransform corner)
                {
                    var images = corner.GetComponentsInChildren<UnityEngine.UI.Graphic>(true);
                    if (images.Length == 0) parts.Add(corner);
                    foreach (var image in images) parts.Add(image.rectTransform);
                }
                Add(graphic.topLeft);
                Add(graphic.topRight);
                Add(graphic.botLeft);
                Add(graphic.botRight);
                Parts = parts.ToArray();
            }
        }

        private static readonly Vector3[] cornersBuffer = new Vector3[4];

        private static void FitBackground(ValuableDiscoverGraphic __instance)
        {
            var graphic = __instance;
            if (!markers.TryGetValue(graphic, out var marker) || !graphic.middle || !graphic.topLeft ||
                !graphic.topRight || !graphic.botLeft || !graphic.botRight) return;

            if (marker.Parts == null) marker.CacheParts(graphic);
            var fill = graphic.middle;
            var toFill = fill.worldToLocalMatrix;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var part in marker.Parts)
            {
                if (!part || !part.gameObject.activeInHierarchy) continue;
                part.GetWorldCorners(cornersBuffer);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 point = toFill.MultiplyPoint3x4(cornersBuffer[i]);
                    if (!Finite(point.x) || !Finite(point.y)) return;
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            }

            var size = max - min;
            if (size.x <= 0f || size.y <= 0f || !Finite(size.x) || !Finite(size.y)) return;
            // Use the old transform to compute the new pivot before changing the fill.
            var pivot = fill.TransformPoint(min + Vector2.Scale(size, fill.pivot));
            fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
            fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
            fill.position = pivot;
        }


        private static void BeginScan(out bool __state)
        {
            __state = scanning;
            scanning = true;
        }

        private static void EndScan(bool __state) => scanning = __state;

        private static void TagMarker(ValuableDiscoverGraphic __instance)
        {
            if (scanning) markers.GetValue(__instance, _ => new Marker());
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
