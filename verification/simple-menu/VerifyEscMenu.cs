using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class VerifyEscMenu
{
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Expected Play Mode.");
        var checks = new List<string>();
        var menu = UnityEngine.Object.FindAnyObjectByType<SimpleGameMenu>();
        if (menu == null) throw new InvalidOperationException("Expected Day1 with the menu loaded.");
        var root = menu.gameObject;
        var input = UnityEngine.Object.FindAnyObjectByType<PlayerInput>();
        var originalKeyboard = Keyboard.current;
        var background = InputSystem.settings.backgroundBehavior;
        var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = null;
        bool originalInput = input.inputIsActive;
        void Check(bool value, string description)
        {
            if (!value) throw new InvalidOperationException(description);
            checks.Add(description);
        }
        UnityEngine.UI.Button Button(string name) => root.GetComponentsInChildren<UnityEngine.UI.Button>(true).Single(b => b.name == name);
        async Task Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            await Frames(2);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            await Frames(2);
        }
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("EscMenuVerification");
            keyboard.MakeCurrent();
            Check(!menu.IsOpen, "Menu starts closed.");
            Check(!Button("Menu Button").gameObject.activeInHierarchy, "No visible menu trigger button.");
            Check(!Resources.FindObjectsOfTypeAll<RectTransform>().Single(t => t.gameObject.scene.IsValid() && t.name == "Controls Card")
                .gameObject.activeInHierarchy, "Empty controls strip is hidden.");

            await Press(Key.Escape);
            Check(menu.IsOpen && !input.inputIsActive, "Esc opens the menu and blocks gameplay input.");
            Check(EventSystem.current.currentSelectedGameObject == Button("Continue Button").gameObject, "Opening focuses Continue.");
            Button("Controls Button").onClick.Invoke();
            Check(EventSystem.current.currentSelectedGameObject == Button("Back Button").gameObject, "Controls focuses Back.");
            await Press(Key.Escape);
            Check(menu.IsOpen && EventSystem.current.currentSelectedGameObject == Button("Controls Button").gameObject,
                "Esc returns from Controls to the main menu.");
            await Press(Key.Escape);
            Check(!menu.IsOpen && input.inputIsActive == originalInput, "Esc closes the menu and restores gameplay input.");
            Check(EventSystem.current.currentSelectedGameObject == null, "Closing clears menu focus.");

            await Press(Key.Escape);
            await Press(Key.Enter);
            Check(!menu.IsOpen && input.inputIsActive == originalInput, "Enter activates Continue and restores gameplay input.");

            input.DeactivateInput();
            await Press(Key.Escape);
            await Press(Key.Escape);
            Check(!menu.IsOpen && !input.inputIsActive, "Closing preserves an existing gameplay input lock.");
            if (originalInput) input.ActivateInput();
            await Press(Key.Escape);
            menu.enabled = false;
            Check(!menu.IsOpen && input.inputIsActive == originalInput, "Disabling the menu releases its input lock.");
            menu.enabled = true;
            await Press(Key.Escape);
            Check(menu.IsOpen, "Esc works after re-enabling the menu.");
            menu.Close();
            foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    Check(button.onClick.GetPersistentTarget(i) != null, button.name + " has a valid event target.");
            var report = Newtonsoft.Json.JsonConvert.SerializeObject(new { passed = true, checks }, Newtonsoft.Json.Formatting.Indented);
            File.WriteAllText("verification/simple-menu/esc-verification.json", report);
            return report;
        }
        finally
        {
            menu.enabled = true;
            menu.Close();
            if (originalInput) input.ActivateInput();
            else input.DeactivateInput();
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
        }
    }

    private static async Task Frames(int count)
    {
        int target = Time.frameCount + count;
        double deadline = EditorApplication.timeSinceStartup + 5;
        while (Time.frameCount < target)
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Game frames did not advance.");
            await Task.Delay(20);
        }
    }
}
