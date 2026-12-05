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
                new("向左移動", "Player/Move", "left"),
                new("向右移動", "Player/Move", "right"),
                new("跳躍", "Player/Jump"),
                new("向上瞄準／飛行", "Player/Move", "up"),
                new("向下瞄準／飛行", "Player/Move", "down"),
                new("飛行加速", "Player/Sprint"),
                new("切換除錯飛行", "Player/ToggleGodMode")
            },
            new Row[]
            {
                new("喝酒／離開走廊", "Player/Drink"),
                new("放屁", "Player/Sober"),
                new("留下／收回身體", "Player/Shadow"),
                new("回檢查點", "Player/Restart"),
                new("重試關卡", "Player/ResetLevel"),
                new("自動通關", "Game/Autopilot"),
                new("示範過關幻影", "Game/RoomGhost")
            },
            new Row[]
            {
                new("暫停／繼續", "Game/Pause"),
                new("繼續對話", "Game/DialogueAdvance"),
                new("跳過對話", "Game/DialogueCancel"),
                new("互動", "Game/NarrativeInteract"),
                new("開啟選關地圖", "Game/LevelMap"),
                new("重計展場時間（長按）", "Game/ExhibitionRestartClock"),
                new("切換簡單模式", "Game/ToggleEasyMode")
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
                {
                    asset.LoadBindingOverridesFromJson(PlayerPrefs.GetString(PrefsKey));
                    MigrateStaffKeys(asset);
                }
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

        private static void MigrateStaffKeys(InputActionAsset asset)
        {
            foreach (var action in asset)
            for (int i = 0; i < action.bindings.Count; i++)
            {
                string path = action.bindings[i].overridePath;
                if (string.Equals(path, KeyboardPath + "p", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(path, KeyboardPath + "9", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(path, KeyboardPath + "numpad9", StringComparison.OrdinalIgnoreCase))
                    action.RemoveBindingOverride(i);
            }

            // An existing custom assignment takes precedence over a newly added staff shortcut.
            foreach (string name in new[] { "Game/Autopilot", "Game/ToggleEasyMode" })
            {
                var staffAction = asset.FindAction(name, true);
                foreach (int slot in Slots(staffAction))
                {
                    var binding = staffAction.bindings[slot];
                    if (binding.overridePath != null) continue;
                    foreach (var action in asset)
                    {
                        if (action == staffAction) continue;
                        foreach (var other in action.bindings)
                            if (string.Equals(other.overridePath, binding.path, StringComparison.OrdinalIgnoreCase))
                                staffAction.ApplyBindingOverride(slot, "");
                    }
                }
            }
        }

        internal static InputAction Action(string path)
        {
            if (!IsGameAction(path)) return InputSystem.actions?.FindAction(path);
            // Recompiling during Play reloads the domain and clears gameActions without re-running Load.
            if (gameActions == null && Application.isPlaying) Load();
            return gameActions?.FindAction(path.Substring("Game/".Length));
        }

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
                string label = KeyLabel(action, index);
                if (!includeAlternates) return label;
                labels.Add(label);
            }
            return labels == null ? "" : string.Join(" / ", labels);
        }

        internal static string KeyLabel(InputAction action, int index) =>
            KeyLabel(action.bindings[index], action.GetBindingDisplayString(index));

        private static string KeyLabel(InputBinding binding, string deviceLabel)
        {
            // The Windows phonetic keyboard can name a physical key after its input symbol.
            // Use the effective binding's layout label in that case, including after rebinding.
            foreach (char c in deviceLabel)
                if (c is >= '\u3105' and <= '\u312F' or >= '\u31A0' and <= '\u31BF' or 'ˉ' or 'ˊ' or 'ˇ' or 'ˋ' or '˙')
                    return binding.ToDisplayString();
            return deviceLabel;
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
            string path = KeyboardPath + key.name;
            string label = KeyLabel(new InputBinding(path), key.displayName);
            if (key.keyCode is Key.Escape or Key.P or Key.Digit9 or Key.Numpad9 || key.keyCode is >= Key.F1 and <= Key.F5)
                return $"{label} 是保留鍵";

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
                    return $"{label} 已用於「{row.Label}」";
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
