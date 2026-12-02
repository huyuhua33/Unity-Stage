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
                Link(stages[^1], GameStage.Intro);
                var extras = EditorBuildSettings.scenes.Where(s => !GameStages.IsGameScene(s.path) && s.path != "Assets/Scenes/StageOne.unity");
                EditorBuildSettings.scenes = stages.Select(stage => new EditorBuildSettingsScene(GameStages.Path(stage), true)).Concat(extras).ToArray();
                StagePlayMode.ApplyDefaultStart();
                return $"Linked Opening → {string.Join(" → ", stages.Skip(1))} → Title and enabled the {stages.Length} story scenes.";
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
                ConfigureLink(scene, from, to);
                LevelMusicInstaller.EnsureScene(scene);
                SimpleGameMenuInstaller.EnsureScene(scene, scene.name);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        internal static void ConfigureLink(Scene scene, GameStage from, GameStage to)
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
            settings.FindProperty("transitionMap").objectReferenceValue = from == GameStage.Intro || to == GameStage.Intro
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
            UnityAction load = to == GameStage.Intro ? flow.LoadTitle : flow.LoadGameplay;
            bool connected = false;
            for (int index = signal.GetPersistentEventCount() - 1; index >= 0; index--)
            {
                if (signal.GetPersistentTarget(index) != flow) continue;
                string method = signal.GetPersistentMethodName(index);
                if (method == load.Method.Name) connected = true;
                else if (method == nameof(SceneFlowManager.LoadGameplay) || method == nameof(SceneFlowManager.LoadTitle))
                    UnityEventTools.RemovePersistentListener(signal, index);
            }
            if (!connected) UnityEventTools.AddPersistentListener(signal, load);
            EditorUtility.SetDirty(source);
            PrefabUtility.RecordPrefabInstancePropertyModifications(source);
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
