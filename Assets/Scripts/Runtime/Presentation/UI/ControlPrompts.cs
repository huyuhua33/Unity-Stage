using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace OverMyDeadBody
{
    internal static class ControlPrompts
    {
        private static Gamepad activePad;
        internal static bool UsingGamepad => activePad != null;
        internal static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            InputSystem.onEvent -= OnInput;
            InputSystem.onDeviceChange -= OnDeviceChange;
            KeyboardBindings.Changed -= NotifyChanged;
            Changed = null;
            activePad = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            activePad = Gamepad.current;
            KeyboardBindings.Changed += NotifyChanged;
            InputSystem.onEvent += OnInput;
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        private static void NotifyChanged() => Changed?.Invoke();

        private static void OnInput(InputEventPtr input, InputDevice device)
        {
            var pad = device as Gamepad;
            if (pad == activePad || (pad == null && device is not Keyboard && device is not Mouse)) return;
            // A deliberate stick movement also counts. Mouse motion and stick drift do not.
            if (input.GetFirstButtonPressOrNull(buttonControlsOnly: pad == null) == null) return;
            activePad = pad;
            NotifyChanged();
        }

        private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device != activePad || change is not (InputDeviceChange.Disconnected or InputDeviceChange.Removed or InputDeviceChange.Disabled)) return;
            activePad = null;
            NotifyChanged();
        }

        internal static string Label(string path, string part = null, bool includeAlternates = false) =>
            UsingGamepad ? GamepadLabel(path, part, includeAlternates) : KeyboardBindings.Label(path, part, includeAlternates);

        internal static string GamepadLabel(string path, string part = null, bool includeAlternates = false)
        {
            var action = KeyboardBindings.Action(path);
            if (action == null) return "";
            var labels = includeAlternates ? new List<string>() : null;
            var pad = activePad ?? Gamepad.current;
            foreach (var binding in action.bindings)
            {
                string controlPath = binding.effectivePath;
                if (controlPath?.StartsWith("<Gamepad>/", StringComparison.OrdinalIgnoreCase) != true) continue;
                if (binding.isPartOfComposite && binding.name != part) continue;
                if (part != null && (controlPath == "<Gamepad>/leftStick" || controlPath == "<Gamepad>/dpad")) controlPath += "/" + part;
                var control = pad == null ? null : InputControlPath.TryFindControl(pad, controlPath);
                string label = InputControlPath.ToHumanReadableString(controlPath,
                    InputControlPath.HumanReadableStringOptions.UseShortNames | InputControlPath.HumanReadableStringOptions.OmitDevice, control);
                if (controlPath == "<Gamepad>/rightStickPress") label = "按下右搖桿";
                if (!includeAlternates) return label;
                labels.Add(label);
            }
            return labels == null ? "" : string.Join(" / ", labels);
        }

        internal static string Resolve(string text)
        {
            if (text == null || !text.Contains("{key:")) return text;
            return text.Replace("{key:Jump}", Label("Player/Jump"))
                .Replace("{key:Sober}", Label("Player/Sober"))
                .Replace("{key:Shadow}", Label("Player/Shadow"));
        }
    }
}
