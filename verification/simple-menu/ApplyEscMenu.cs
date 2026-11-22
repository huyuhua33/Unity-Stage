using System;
using System.IO;
using System.Linq;
using OverMyDeadBody;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public static class ApplyEscMenu
{
    private const string PrefabPath = "Assets/Prefabs/Presentation/Simple Game Menu.prefab";

    public static string Run()
    {
        var scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.path != "Assets/Scenes/Day1.unity" || scene.isDirty)
            throw new InvalidOperationException("Expected saved Day1 in Edit Mode.");
        Directory.CreateDirectory("verification/simple-menu/before-esc");
        Backup(scene.path, "Day1.unity");
        Backup(PrefabPath, "Simple Game Menu.prefab");
        var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var menu = prefab.GetComponent<SimpleGameMenu>() ?? prefab.AddComponent<SimpleGameMenu>();
            var buttons = prefab.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            UnityEngine.UI.Button Button(string name) => buttons.Single(b => b.name == name);
            var overlay = prefab.transform.Find("Menu Overlay");
            var serialized = new SerializedObject(menu);
            serialized.FindProperty("overlay").objectReferenceValue = overlay.gameObject;
            serialized.FindProperty("mainPanel").objectReferenceValue = overlay.Find("Main Panel").gameObject;
            serialized.FindProperty("controlsPanel").objectReferenceValue = overlay.Find("Controls Panel").gameObject;
            serialized.FindProperty("continueButton").objectReferenceValue = Button("Continue Button");
            serialized.FindProperty("controlsButton").objectReferenceValue = Button("Controls Button");
            serialized.FindProperty("backButton").objectReferenceValue = Button("Back Button");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Button("Menu Button").onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            Button("Menu Button").gameObject.SetActive(false);
            Wire(Button("Continue Button"), menu.Close);
            Wire(Button("Controls Button"), menu.ShowControls);
            Wire(Button("Back Button"), menu.ShowMain);
            prefab.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Navigation Hint").text =
                "ESC TO RESUME  /  ARROWS + ENTER TO SELECT";
            overlay.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }

        var root = scene.GetRootGameObjects().Single(g => g.name == "Simple Game Menu");
        foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true)
            .Where(b => b.name == "Menu Button" || b.name == "Continue Button"
                || b.name == "Controls Button" || b.name == "Back Button"))
        {
            var settings = new SerializedObject(button);
            PrefabUtility.RevertPropertyOverride(settings.FindProperty("m_OnClick"), InteractionMode.AutomatedAction);
        }
        var controller = root.GetComponent<SimpleGameMenu>();
        var config = new SerializedObject(controller);
        config.FindProperty("playerInput").objectReferenceValue = scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<PlayerInput>(true)).Single();
        config.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(controller);

        var events = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EventSystem>(true)).Single();
        events.firstSelectedGameObject = null;
        EditorUtility.SetDirty(events);
        var card = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RectTransform>(true))
            .Single(t => t.name == "Controls Card").gameObject;
        card.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(card);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Day1.");
        AssetDatabase.SaveAssets();
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        return "Saved Esc menu controller, hidden Menu Button, corrected focus/input actions, and hidden empty controls background.";
    }

    private static void Backup(string path, string name)
    {
        var destination = "verification/simple-menu/before-esc/" + name;
        if (!File.Exists(destination)) File.Copy(path, destination);
    }

    private static void Wire(UnityEngine.UI.Button button, UnityEngine.Events.UnityAction action)
    {
        button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
        UnityEventTools.AddPersistentListener(button.onClick, action);
    }
}
