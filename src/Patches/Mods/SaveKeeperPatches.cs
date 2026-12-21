using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using SolidPatches.Core;
using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Mods
{
    internal static class SaveKeeperPatches
    {
        private static ConfigEntry<bool> selector, restore;
        private static Func<string> currentSave;
        private static Func<MenuManager, bool> popupBusy;

        internal static void Install(PatchManager manager, ConfigFile config)
        {
            var mod = Find(SaveKeeper, "1.4.0");
            if (mod == null) return;

            manager.Try("SaveKeeperHotkeys", hooks =>
            {
                const string section = "SaveKeeper";
                selector = config.Bind(section, "EnableF7", true, "Allow the SaveKeeper menu shortcut (default F7), including rebindings.");
                restore = config.Bind(section, "EnableF9", true, "Allow the SaveKeeper restore shortcut (default F9), including rebindings.");

                var plugin = mod.GetType("ZichenSaveKeeperPlugin", true);
                var window = mod.GetType("ZichenSaveKeeperPlugin+SaveSelectorBehaviour", true);
                currentSave = (Func<string>)Require(plugin, "GetCurrentSaveFileName", typeof(string), true)
                    .CreateDelegate(typeof(Func<string>));
                popupBusy = (Func<MenuManager, bool>)Require(plugin, "IsPopupSlotBusy", typeof(bool), true, typeof(MenuManager))
                    .CreateDelegate(typeof(Func<MenuManager, bool>));

                var patch = new HarmonyMethod(typeof(SaveKeeperPatches), nameof(FilterInput));
                hooks.Patch(Require(window, "Update", typeof(void), false), transpiler: patch);
                hooks.Patch(Require(plugin, "Update", typeof(void), false), transpiler: patch);
                return true;
            });
        }

        // Replace just the named input check, leaving cursor handling, Escape and autosaves intact.
        private static IEnumerable<CodeInstruction> FilterInput(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var code = new List<CodeInstruction>(instructions);
            bool isSelector = original.DeclaringType.Name == "SaveSelectorBehaviour";
            string fieldName = isSelector ? "SaveSelectorInputKey" : "ManualRestoreInputKey";
            var input = Require(typeof(SemiFunc), "InputDown", typeof(bool), true, typeof(InputKey));
            var replacement = Require(typeof(SaveKeeperPatches), isSelector ? nameof(SelectorDown) : nameof(RestoreDown),
                typeof(bool), true, typeof(InputKey));
            int matches = 0;
            for (int i = 1; i < code.Count; i++)
            {
                if (code[i - 1].opcode != OpCodes.Ldsfld || !(code[i - 1].operand is FieldInfo field) ||
                    field.Name != fieldName || !code[i].Calls(input)) continue;
                code[i].operand = replacement;
                matches++;
            }
            if (matches != 1) throw new InvalidOperationException($"Unexpected SaveKeeper input pattern for {fieldName}.");
            return code;
        }

        private static bool SelectorDown(InputKey key) => selector.Value && SemiFunc.InputDown(key);

        private static bool RestoreDown(InputKey key)
        {
            if (!restore.Value || !SemiFunc.InputDown(key)) return false;
            if (!RunManager.instance || !SemiFunc.IsMainMenu() ||
                !StatsManager.instance || !string.IsNullOrWhiteSpace(currentSave())) return true;

            // PagePopUp can create the dialog before the menu page index changes.
            // Check the live dialog as well as SaveKeeper's scheduled popup state.
            var popup = MenuPagePopUp.instance;
            return MenuManager.instance && !(popup && popup.isActiveAndEnabled) &&
                !popupBusy(MenuManager.instance);
        }
    }
}
