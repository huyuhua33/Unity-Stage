using System;
using System.IO;
using System.Linq;
using System.Reflection;
using OverMyDeadBody.Abilities;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody.Editor
{
    public static class SimpleGameMenuInstaller
    {
        private const string MenuPrefab = "Assets/Prefabs/Presentation/Simple Game Menu.prefab";
        private const string MainContent = "Menu Overlay/Main Panel/Content/";
        private const string ControlsContent = "Menu Overlay/Controls Panel/Content/";
        private static readonly string[] Scenes = { "Opening", "Day1", "Day2", "Day3", "Day4", "Day5", "JumpPractice", "SkillSandbox", "IntroDemo" };

        [MenuItem("Over My Dead Body/Stages/Apply Shared Game Menu", false, 41)]
        public static void RunFromMenu() => Debug.Log(Install());

        public static string Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before installing the game menu.");
            var original = SceneManager.GetActiveScene();
            if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Save the open scenes before installing the game menu.");

            try
            {
                foreach (string name in Scenes)
                {
                    string path = $"Assets/Scenes/{name}.unity";
                    Scene scene = SceneManager.GetSceneByPath(path);
                    bool opened = !scene.isLoaded;
                    if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        EnsureScene(scene, name);
                        if (!EditorSceneManager.SaveScene(scene))
                            throw new IOException("Could not save " + path);
                    }
                    finally
                    {
                        if (opened) EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
            finally
            {
                if (original.IsValid() && original.isLoaded)
                    SceneManager.SetActiveScene(original);
            }

            return $"Shared game menu installed in {Scenes.Length} scenes.";
        }

        internal static void EnsureScene(Scene scene, string name)
        {
            var roots = scene.GetRootGameObjects();
            var menu = FindInScene<SimpleGameMenu>(roots);
            if (menu == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MenuPrefab);
                menu = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).GetComponent<SimpleGameMenu>();
            }

            var input = FindInScene<PlatformerInput>(roots);
            var data = new SerializedObject(menu);
            data.FindProperty("playerInput").objectReferenceValue = input == null ? null : input.GetComponent<PlayerInput>();
            data.ApplyModifiedPropertiesWithoutUndo();

            var restart = (UnityEvent)typeof(SimpleGameMenu).GetField("restartInPlace", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(menu);
            if (restart.GetPersistentEventCount() == 0)
            {
                if (name == "Day5")
                    UnityEventTools.AddPersistentListener(restart, FindInScene<LevelProgressController>(roots).RetryCheckpoint);
                if (name == "IntroDemo")
                    UnityEventTools.AddPersistentListener(restart, FindInScene<IntroStage>(roots).Replay);
                if (name == "SkillSandbox")
                    UnityEventTools.AddPersistentListener(restart, FindInScene<AbilitySandbox>(roots).Restart);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
            ConfigureLabels(menu.transform, name);

            if (FindInScene<EventSystem>(roots) == null)
            {
                var events = new GameObject("UI Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
                SceneManager.MoveGameObjectToScene(events, scene);
            }

            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static T FindInScene<T>(GameObject[] roots) where T : Component =>
            roots.SelectMany(root => root.GetComponentsInChildren<T>(true)).SingleOrDefault();

        private static void ConfigureLabels(Transform menu, string name)
        {
            SetText(menu, MainContent + "Chapter", name switch
            {
                "Opening" => "OPENING",
                "IntroDemo" => "INTRO DEMO",
                "Day1" => "DAY 01  /  NIGHT OFFICE",
                "Day2" => "DAY 02  /  NIGHT STREET",
                "Day3" => "DAY 03  /  WAREHOUSE",
                "Day4" => "DAY 04  /  FACTORY",
                "Day5" => "DAY 05  /  METRO",
                "JumpPractice" => "JUMP PRACTICE",
                _ => "SKILL SANDBOX"
            });

            if (name is "Day1" or "Day2")
                SetControl(menu, "Decrease drunkenness", "K", "Fart / lower drunkenness");
            if (name is "Day1" or "Day2" or "Day3" or "Day4" or "Day5")
                SetControl(menu, "Restart level", "R", "Return to checkpoint");
            if (name is "Day3" or "Day4" or "Day5")
            {
                SetControl(menu, "Increase drunkenness", "TOUCH", "Pick up beer");
                SetControl(menu, "Decrease drunkenness", "K", "Fart / spend a bottle");
                SetControl(menu, "Use skill", "J", "Leave or recall body");
            }

            if (name == "Day5") SetText(menu, MainContent + "Restart Button/Label", "重試房間");

            bool intro = name is "Opening" or "IntroDemo";
            SetVisible(menu, ControlsContent + "Use skill", name is "Day3" or "Day4" or "Day5" or "SkillSandbox");
            SetVisible(menu, ControlsContent + "Decrease drunkenness", !intro);
            SetVisible(menu, ControlsContent + "Increase drunkenness", name != "JumpPractice");
            if (intro)
                SetControl(menu, "Increase drunkenness", "BACKSPACE", "Skip intro");

            if (name == "Opening")
            {
                SetVisible(menu, MainContent + "Return To Title Button", false);
                SetVisible(menu, ControlsContent + "Move", false);
                SetVisible(menu, ControlsContent + "Jump", false);
                SetControl(menu, "Restart level", "ENTER / CLICK", "Advance / start game");
                SetText(menu, MainContent + "Restart Button/Label", "重播開場");
            }
        }

        private static void SetControl(Transform menu, string row, string keys, string action)
        {
            SetText(menu, ControlsContent + row + "/Keys", keys);
            SetText(menu, ControlsContent + row + "/Action", action);
        }

        private static void SetText(Transform menu, string path, string text)
        {
            var label = menu.Find(path).GetComponent<TMP_Text>();
            label.text = text;
            PrefabUtility.RecordPrefabInstancePropertyModifications(label);
        }

        private static void SetVisible(Transform menu, string path, bool visible)
        {
            var child = menu.Find(path).gameObject;
            child.SetActive(visible);
            PrefabUtility.RecordPrefabInstancePropertyModifications(child);
        }
    }
}
