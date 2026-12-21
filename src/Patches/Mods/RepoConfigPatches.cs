using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HarmonyLib;
using SolidPatches.Core;
using UnityEngine;
using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Mods
{
    internal static class RepoConfigPatches
    {
        // Keep only session state. The menu destroys its buttons each time it closes.
        private static readonly ConditionalWeakTable<object, string> ids = new();
        private static FieldInfo selected, click, inputSystem, valueChanged;
        private static MethodInfo setValue;
        private static Type inputField;
        private static string query = "", selectedId;
        private static Action reopen;

        internal static void Install(PatchManager manager, ConfigFile config)
        {
            if (!config.Bind("REPOConfig", "RememberModMenu", true,
                "Restore the MODS search and last opened mod during this game session. Restart to apply.").Value) return;
            var mod = Find(RepoConfig, "1.4.0");
            if (mod == null) return;
            manager.Try("RememberModMenu", hooks =>
            {
                var menu = mod.GetType("REPOConfig.ConfigMenu", true);
                selected = Field(menu, "lastClickedModButton");
                var button = selected.FieldType;
                var lib = button.Assembly;
                const string ns = "MenuLib.MonoBehaviors.";
                var page = lib.GetType(ns + "REPOPopupPage", true);
                inputField = lib.GetType(ns + "REPOInputField", true);
                click = Field(button, "onClick");
                inputSystem = Field(inputField, "inputStringSystem");
                valueChanged = Field(inputSystem.FieldType, "onValueChanged");
                setValue = Require(inputSystem.FieldType, "SetValue", typeof(void), false, typeof(string), typeof(bool));
                if (!selected.IsStatic || click.FieldType != typeof(Action) || valueChanged.FieldType != typeof(Action<string>))
                    throw new InvalidOperationException("Unsupported MODS menu callbacks.");

                HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(RepoConfigPatches), name);
                hooks.Patch(Require(menu, "MakeModListButton", typeof(RectTransform), true,
                    typeof(string), typeof(Transform), typeof(string), typeof(List<ConfigEntryBase>)),
                    postfix: Hook(nameof(RegisterButton)));
                hooks.Patch(Require(menu, "CreateModList", typeof(void), true, page),
                    postfix: Hook(nameof(RestoreSearch)));
                hooks.Patch(Require(menu, "CreateModMenu", typeof(void), true),
                    prefix: Hook(nameof(BeforeOpen)), postfix: Hook(nameof(AfterOpen)));
                return true;
            });
        }

        private static FieldInfo Field(Type type, string name) =>
            type.GetField(name, All) ?? throw new MissingFieldException(type.FullName, name);

        private static void BeforeOpen()
        {
            reopen = null;
            // Read the committed selection before REPOConfig clears it. A cancelled
            // unsaved-changes prompt must not select the button that triggered it.
            object previous = selected.GetValue(null);
            if (previous != null && ids.TryGetValue(previous, out var id)) selectedId = id;
        }

        private static void RegisterButton(RectTransform __result, string __2)
        {
            if (!__result || string.IsNullOrEmpty(__2)) return;
            var button = __result.GetComponent(selected.FieldType);
            if (!button || !(click.GetValue(button) is Action open)) return;
            ids.Remove(button);
            ids.Add(button, __2);
            if (__2 == selectedId) reopen = open;
        }

        private static void RestoreSearch(Component __0)
        {
            try
            {
                var field = __0.GetComponentInChildren(inputField, true);
                if (!field || !(inputSystem.GetValue(field) is Component input) || !input) return;
                var changed = (Action<string>)valueChanged.GetValue(input);
                valueChanged.SetValue(input, changed + (Action<string>)Remember);
                // Notify REPOConfig so the list matches the restored text.
                if (query.Length != 0) setValue.Invoke(input, new object[] { query, true });
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"Could not restore MODS search. {ex}"); }
        }

        private static void Remember(string value) => query = value ?? "";

        private static void AfterOpen()
        {
            var open = reopen;
            reopen = null;
            // Wait until the left page is open before adding the selected page on top.
            try { open?.Invoke(); }
            catch (Exception ex) { Plugin.Log.LogWarning($"Could not reopen mod settings. {ex}"); }
        }
    }
}
