using System;
using BepInEx.Configuration;
using UnityEngine;

namespace SolidPatches.Patches.Mods
{
    internal enum ScanSound
    {
        MapOpen, MapClose, TinyGlitch, ShortGlitch, Upgrade, MenuTick, MenuConfirm, MenuHover, None
    }

    internal static class ScannerAudio
    {
        private static ConfigEntry<ScanSound> choice;
        private static ConfigEntry<float> volume;
        private static ScanSound? warned;

        internal static void Bind(ConfigFile config)
        {
            choice = config.Bind("REPO Scanner", "ScanSound", ScanSound.ShortGlitch,
                "Local vanilla sound on a successful scan. Independent of the screen effect.");
            volume = config.Bind("REPO Scanner", "ScanVolume", 1f,
                new ConfigDescription("Multiplier for the selected vanilla sound. Zero mutes it.",
                    new AcceptableValueRange<float>(0f, 2f)));
        }

        private static Sound Resolve(ScanSound selected)
        {
            var map = MapToolController.instance;
            if (!map && PlayerAvatar.instance) map = PlayerAvatar.instance.mapToolController;
            var glitch = CameraGlitch.Instance;
            var menu = MenuManager.instance;
            return selected switch
            {
                ScanSound.MapOpen when map => map.SoundStart,
                ScanSound.MapClose when map => map.SoundStop,
                ScanSound.TinyGlitch when glitch => glitch.GlitchTiny,
                ScanSound.ShortGlitch when glitch => glitch.GlitchShort,
                ScanSound.Upgrade when glitch => glitch.Upgrade,
                ScanSound.MenuTick when menu => menu.soundTick,
                ScanSound.MenuConfirm when menu => menu.soundConfirm,
                ScanSound.MenuHover when menu => menu.soundHover,
                _ => null
            };
        }

        internal static void Play()
        {
            var selected = choice.Value;
            if (selected == ScanSound.None || volume.Value <= 0f) return;
            try
            {
                var sound = Resolve(selected);
                if (sound?.Sounds == null || sound.Sounds.Length == 0)
                {
                    Warn(selected, "no clip available in the current scene");
                    return;
                }

                var camera = CameraGlitch.Instance;
                var listener = camera ? camera.transform : PlayerController.instance ? PlayerController.instance.transform : null;
                if (!listener) return;
                sound.Play(listener.position, volume.Value);
                warned = null;
            }
            catch (Exception ex)
            {
                Warn(selected, ex.Message);
            }
        }

        private static void Warn(ScanSound selected, string reason)
        {
            if (warned == selected) return;
            warned = selected;
            Plugin.Log.LogWarning($"Scanner sound {selected} unavailable: {reason}");
        }
    }
}
