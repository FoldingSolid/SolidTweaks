using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using SolidPatches.Core;
using UnityEngine;
using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Mods
{
    internal enum ScanEffect { Vignette, TinyGlitch, VignetteAndGlitch, None }
    internal enum ScanColor { Blue, Red, Yellow, Green, White }
    internal enum RechargePosition { Top, Bottom, NearCursor }
    internal enum RechargeStyle { Battery, OverchargeRing, None }

    internal static class ScannerHudPatches
    {
        private static ConfigEntry<ScanEffect> effect;
        private static ConfigEntry<ScanColor> scanColor;

        private static readonly FieldInfo StaminaBase = typeof(SemiUI).GetField("originalTextColor", All);

        private static Color StaminaYellow()
        {
            // EnergyUI flashes white briefly. Use the base color saved by SemiUI.Start.
            var energy = EnergyUI.instance;
            if (energy && StaminaBase?.GetValue(energy) is Color original && original.a > 0f)
                return new Color(original.r, original.g, original.b, 1f);
            if (energy && energy.uiText)
            {
                var current = energy.uiText.color;
                return new Color(current.r, current.g, current.b, 1f);
            }
            return new Color32(255, 221, 58, 255);
        }

        private static Color Palette(ScanColor choice) => choice switch
        {
            ScanColor.Red => new Color32(255, 72, 72, 255),
            ScanColor.Yellow => StaminaYellow(),
            ScanColor.Green => new Color32(82, 255, 132, 255),
            ScanColor.White => Color.white,
            _ => new Color32(84, 226, 255, 255)
        };
        private static ConfigEntry<RechargeStyle> meter;
        private static ConfigEntry<RechargePosition> position;
        private static ConfigEntry<float> cooldown, vignetteIntensity;
        private static ConfigEntry<bool> createGui;
        private static Func<float> remaining;
        private static FieldInfo lastScan;
        private static ScannerHud hud;
        private static bool reported;

        internal static void Install(PatchManager manager, Assembly mod, ConfigFile config)
        {
            const string section = "REPO Scanner";
            if (!config.Bind(section, "ReplaceScannerUI", true,
                "Replace Scanner text and bars with a text-free HUD and scan effects. Restart to apply.").Value) return;

            manager.Try("ScannerHUD", hooks =>
            {
                MigrateEffect(config);
                effect = config.Bind(section, "ScanEffect", ScanEffect.VignetteAndGlitch,
                    "Local effect on a successful scan. Choose the sound separately.");
                scanColor = config.Bind(section, "ScanColor", ScanColor.Yellow,
                    "Color of the vignette and recharge meter. Yellow follows the stamina text. Applies on the next scan.");
                ScannerAudio.Bind(config);
                vignetteIntensity = config.Bind(section, "VignetteIntensity", 1f,
                    new ConfigDescription("Peak edge intensity for all vignette effects. Zero disables the vignette.",
                        new AcceptableValueRange<float>(0f, 1f)));
                position = config.Bind(section, "RechargePosition", RechargePosition.NearCursor,
                    "Place the meter at the top, bottom or below the crosshair. Applies on the next scan.");
                meter = config.Bind(section, "RechargeStyle", RechargeStyle.Battery,
                    "Text-free scanner cooldown display. Requires Create GUI in Scanner.");
                var scanner = mod.GetType("REPO_Scanner.Scanner", true);
                var gui = mod.GetType("REPO_Scanner.ScannerGUI", true);
                var settings = mod.GetType("REPO_Scanner.ConfigManager", true);
                cooldown = ReadSetting<float>(settings, "cooldown");
                createGui = ReadSetting<bool>(settings, "toCreateGUI");
                lastScan = scanner.GetField("lastScanTime", All);
                if (lastScan?.FieldType != typeof(float) || !lastScan.IsStatic)
                    throw new MissingFieldException(scanner.FullName, "lastScanTime");
                remaining = (Func<float>)Require(scanner, "GetRemainingCooldown", typeof(float), true)
                    .CreateDelegate(typeof(Func<float>));

                HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(ScannerHudPatches), name);
                hooks.Patch(Require(scanner, "Scan", typeof(void), true),
                    prefix: Hook(nameof(BeforeScan)), postfix: Hook(nameof(AfterScan)));
                // Both GUI versions consult this method before rendering. Leave marker creation alone.
                hooks.Patch(Require(gui, "ShouldShowGUI", typeof(bool), false),
                    postfix: Hook(nameof(HideOriginal)));
                return true;
            });
        }

        // BepInEx 5 holds saved, not-yet-bound values here. Translate old enum names
        // before binding so existing configurations don't generate parse warnings.
        private static void MigrateEffect(ConfigFile config)
        {
            var key = new ConfigDefinition("REPO Scanner", "ScanEffect");
            var property = typeof(ConfigFile).GetProperty("OrphanedEntries", All);
            if (property?.GetValue(config) is System.Collections.Generic.IDictionary<ConfigDefinition, string> saved &&
                saved.TryGetValue(key, out var old))
            {
                switch (old)
                {
                    case "Sweep": saved[key] = nameof(ScanEffect.None); break;
                    case "SweepAndVignette": saved[key] = nameof(ScanEffect.Vignette); break;
                    case "GlitchSweepAndVignette": saved[key] = nameof(ScanEffect.VignetteAndGlitch); break;
                }
            }
        }

        private static ConfigEntry<T> ReadSetting<T>(Type settings, string name) =>
            settings.GetField(name, All)?.GetValue(null) as ConfigEntry<T>
                ?? throw new MissingFieldException(settings.FullName, name);

        private static void HideOriginal(ref bool __result) => __result = false;

        private static void BeforeScan(out float __state) => __state = (float)lastScan.GetValue(null);

        private static void AfterScan(float __state)
        {
            // Scanner returns early on cooldown. Only a completed scan commits lastScanTime.
            if ((float)lastScan.GetValue(null) == __state) return;
            ScannerAudio.Play();
            try
            {
                var choice = effect.Value;
                var tint = Palette(scanColor.Value);

                bool combined = choice == ScanEffect.VignetteAndGlitch;
                var style = createGui.Value ? meter.Value : RechargeStyle.None;

                var canvas = HUDCanvas.instance;
                if (canvas && (style != RechargeStyle.None || hud))
                {
                    if (!hud || hud.transform.parent != canvas.transform)
                    {
                        Cleanup();
                        hud = ScannerHud.Create(canvas.transform);
                    }
                    hud.Play(style, position.Value, cooldown.Value, remaining, tint);
                }
                if ((combined || choice == ScanEffect.TinyGlitch) && CameraGlitch.Instance && CameraGlitch.Instance.Animator)
                {
                    // PlayTiny also emits audio. Trigger only its animation to avoid double playback.
                    var glitch = CameraGlitch.Instance;
                    glitch.Animator.SetTrigger("Tiny");
                    glitch.Animator.SetInteger("Index", UnityEngine.Random.Range(0, glitch.GlitchTinyCount));
                }
                if ((combined || choice == ScanEffect.Vignette) && vignetteIntensity.Value > 0f && PostProcessing.Instance)
                {
                    var post = PostProcessing.Instance;
                    // Lower priority than gameplay effects such as damage.
                    post.VignetteOverride(tint, vignetteIntensity.Value, 0.55f, 14f, 4f, 0.24f, post.gameObject, 100);
                }
            }
            catch (Exception ex)
            {
                if (!reported) Plugin.Log.LogWarning($"Scanner HUD could not play: {ex}");
                reported = true;
            }
        }

        internal static void Cleanup()
        {
            if (hud) UnityEngine.Object.Destroy(hud.gameObject);
            hud = null;
        }
    }
}
