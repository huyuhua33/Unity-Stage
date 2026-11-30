using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody.Editor
{
    public static class GameFlowInstaller
    {
        [MenuItem("Over My Dead Body/Stages/Repair Scene Links", false, 40)]
        public static void RunFromMenu() => Debug.Log(Install());

        public static string Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode before linking scenes.");
            var stages = (GameStage[])Enum.GetValues(typeof(GameStage));
            foreach (var stage in stages)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameStages.Path(stage)) == null)
                    throw new InvalidOperationException("Missing scene: " + GameStages.Path(stage));

            Scene original = SceneManager.GetActiveScene();
            try
            {
                for (int i = 0; i < stages.Length - 1; i++) Link(stages[i], stages[i + 1]);
                var extras = EditorBuildSettings.scenes.Where(s => !GameStages.IsGameScene(s.path) && s.path != "Assets/Scenes/StageOne.unity");
                EditorBuildSettings.scenes = stages.Select(stage => new EditorBuildSettingsScene(GameStages.Path(stage), true)).Concat(extras).ToArray();
                StagePlayMode.ApplyDefaultStart();
                return "Linked Opening → Day1 → Day2 → Day3 → Day4 and enabled the five story scenes.";
            }
            finally
            {
                if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            }
        }

        private static void Link(GameStage from, GameStage to)
        {
            string path = GameStages.Path(from);
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var flow = roots.SelectMany(r => r.GetComponentsInChildren<SceneFlowManager>(true))
                    .SingleOrDefault(manager => manager.GetComponentInParent<SimpleGameMenu>() == null);
                if (flow == null)
                {
                    var manager = new GameObject("Scene Flow Manager");
                    SceneManager.MoveGameObjectToScene(manager, scene);
                    flow = manager.AddComponent<SceneFlowManager>();
                }
                var settings = new SerializedObject(flow);
                settings.FindProperty("gameplayScene").stringValue = GameStages.Path(to);
                settings.FindProperty("transitionMap").objectReferenceValue = from == GameStage.Intro
                    ? null
                    : AssetDatabase.LoadAssetAtPath<GameObject>(LevelSelectionMapInstaller.PrefabPath)?.GetComponent<LevelSelectionMap>();
                settings.ApplyModifiedProperties();

                MonoBehaviour source;
                UnityEvent signal;
                if (from == GameStage.Intro)
                {
                    var intro = roots.SelectMany(r => r.GetComponentsInChildren<IntroStage>(true)).Single();
                    intro.keyboardControl = true;
                    var introSettings = new SerializedObject(intro);
                    introSettings.FindProperty("showGameplayPreview").boolValue = false;
                    introSettings.ApplyModifiedProperties();
                    source = intro;
                    signal = intro.onGameplay;
                }
                else
                {
                    var progress = roots.SelectMany(r => r.GetComponentsInChildren<LevelProgressController>(true)).Single();
                    source = progress;
                    signal = (UnityEvent)typeof(LevelProgressController).GetField("onCompleted", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(progress);
                }
                bool connected = Enumerable.Range(0, signal.GetPersistentEventCount())
                    .Any(i => signal.GetPersistentTarget(i) == flow && signal.GetPersistentMethodName(i) == nameof(SceneFlowManager.LoadGameplay));
                if (!connected) UnityEventTools.AddPersistentListener(signal, flow.LoadGameplay);
                EditorUtility.SetDirty(source);
                PrefabUtility.RecordPrefabInstancePropertyModifications(source);
                EditorSceneManager.MarkSceneDirty(scene);
                LevelMusicInstaller.EnsureScene(scene);
                SimpleGameMenuInstaller.EnsureScene(scene, scene.name);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
