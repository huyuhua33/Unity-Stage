using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace OverMyDeadBody
{
    internal static class KeyboardBindings
    {
        private const string PrefsKey = "OMDB.KeyboardBindings.v1";
        private const string KeyboardPath = "<Keyboard>/";
        internal const string EscapePath = KeyboardPath + "escape";

        internal readonly struct Row
        {
            public readonly string Label;
            public readonly string ActionPath;
            public readonly string Part;

            public Row(string label, string actionPath, string part = null)
            {
                Label = label;
                ActionPath = actionPath;
                Part = part;
            }
        }

        internal static readonly Row[][] Pages =
        {
            new Row[]
            {
                new("Move left", "Player/Move", "left"),
                new("Move right", "Player/Move", "right"),
                new("Jump", "Player/Jump"),
                new("Fly up", "Player/Move", "up"),
                new("Fly down", "Player/Move", "down"),
                new("Fly faster", "Player/Sprint"),
                new("Toggle flight", "Player/ToggleGodMode")
            },
            new Row[]
            {
                new("Drink / exit intro corridor", "Player/Drink"),
                new("Fart", "Player/Sober"),
                new("Leave / recall body", "Player/Shadow"),
                new("Return to checkpoint", "Player/Restart"),
                new("Restart level", "Player/ResetLevel"),
                new("Autopilot", "Game/Autopilot")
            },
            new Row[]
            {
                new("Pause / resume", "Game/Pause"),
                new("Advance dialogue", "Game/DialogueAdvance"),
                new("Skip dialogue", "Game/DialogueCancel"),
                new("Interact", "Game/NarrativeInteract"),
                new("Open level map", "Game/LevelMap")
            }
        };

        internal static event Action Changed;
        private static InputActionMap gameActions;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Changed = null;
            gameActions?.Disable();
            gameActions = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            var asset = InputSystem.actions;
            if (asset == null) return;
            // PlayerInput can filter the project asset to its paired devices. Pause
            // and dialogue must still hear any connected keyboard, mouse or gamepad.
            var template = asset.FindActionMap("Game", true);
            template.Disable();
            gameActions ??= InputActionMap.FromJson(template.ToJson())[0];
            asset.RemoveAllBindingOverrides();

            try
            {
                if (PlayerPrefs.HasKey(PrefsKey))
                    asset.LoadBindingOverridesFromJson(PlayerPrefs.GetString(PrefsKey));
            }
            catch (ArgumentException exception)
            {
                asset.RemoveAllBindingOverrides();
                Debug.LogWarning($"Could not load keyboard bindings: {exception.Message}");
            }

            foreach (var page in Pages)
            foreach (var row in page)
                if (IsGameAction(row.ActionPath))
                    SyncRow(row, asset.FindAction(row.ActionPath), Action(row.ActionPath));
            gameActions.Enable();
        }

        private static bool IsGameAction(string path) => path.StartsWith("Game/", StringComparison.Ordinal);

        internal static InputAction Action(string path) => IsGameAction(path)
            ? gameActions?.FindAction(path.Substring("Game/".Length))
            : InputSystem.actions?.FindAction(path);

        internal static IEnumerable<int> Slots(InputAction action, string part = null)
        {
            if (action == null) yield break;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.groups?.Trim(';') != "Keyboard&Mouse"
                    || binding.path?.StartsWith(KeyboardPath, StringComparison.OrdinalIgnoreCase) != true) continue;
                if (part == null ? !binding.isPartOfComposite : binding.isPartOfComposite && binding.name == part)
                    yield return i;
            }
        }

        internal static string Label(string path, string part = null, bool includeAlternates = false)
        {
            var action = Action(path);
            var labels = includeAlternates ? new List<string>() : null;
            foreach (int index in Slots(action, part))
            {
                string label = action.GetBindingDisplayString(index);
                if (!includeAlternates) return label;
                labels.Add(label);
            }
            return labels == null ? "" : string.Join(" / ", labels);
        }

        internal static string ResolvePrompts(string text)
        {
            if (text == null || !text.Contains("{key:")) return text;
            return text.Replace("{key:Jump}", Label("Player/Jump"))
                .Replace("{key:Sober}", Label("Player/Sober"))
                .Replace("{key:Shadow}", Label("Player/Shadow"));
        }

        // PlayerInput can clone the project asset when multiple Runner objects are enabled.
        internal static void SyncPlayer(PlayerInput player)
        {
            var shared = InputSystem.actions;
            var local = player.actions;
            if (shared == null || local == null || local == shared) return;
            foreach (var page in Pages)
            foreach (var row in page)
                if (!IsGameAction(row.ActionPath))
                    SyncRow(row, Action(row.ActionPath), local.FindAction(row.ActionPath));
        }

        private static void SyncRow(Row row, InputAction source, InputAction target)
        {
            if (target == null) return;
            foreach (int index in Slots(source, row.Part))
                ApplyOverride(target, index, source.bindings[index].overridePath);
        }

        // An empty message means the new binding was accepted.
        internal static string Rebind(InputAction action, int index, KeyControl key)
        {
            if (key.keyCode == Key.Escape || key.keyCode is >= Key.F1 and <= Key.F5)
                return $"{key.displayName} is reserved";

            string path = KeyboardPath + key.name;
            string defaultPath = action.bindings[index].path;
            foreach (var page in Pages)
            foreach (var row in page)
            {
                var other = Action(row.ActionPath);
                foreach (int otherIndex in Slots(other, row.Part))
                {
                    if (other == action && otherIndex == index) continue;
                    var binding = other.bindings[otherIndex];
                    if (!string.Equals(path, binding.effectivePath, StringComparison.OrdinalIgnoreCase)) continue;
                    // Preserve shared defaults such as W for jumping and flying up.
                    if (string.Equals(defaultPath, binding.path, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(path, defaultPath, StringComparison.OrdinalIgnoreCase)) continue;
                    return $"{key.displayName} is assigned to {row.Label}";
                }
            }

            SetBinding(action, index, string.Equals(path, defaultPath, StringComparison.OrdinalIgnoreCase) ? null : path);
            PlayerPrefs.SetString(PrefsKey, InputSystem.actions.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
            Changed?.Invoke();
            return "";
        }

        private static void SetBinding(InputAction action, int index, string path)
        {
            ApplyOverride(action, index, path);
            if (ReferenceEquals(action.actionMap, gameActions))
                ApplyOverride(InputSystem.actions.FindAction(action.id), index, path);
        }

        private static void ApplyOverride(InputAction action, int index, string path)
        {
            if (path == null) action.RemoveBindingOverride(index);
            else action.ApplyBindingOverride(index, path);
        }

        internal static void RestoreDefaults()
        {
            foreach (var page in Pages)
            foreach (var row in page)
            {
                var action = Action(row.ActionPath);
                foreach (int index in Slots(action, row.Part))
                    SetBinding(action, index, null);
            }
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
