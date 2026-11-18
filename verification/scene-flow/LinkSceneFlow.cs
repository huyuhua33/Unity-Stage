using System;
using System.Linq;
using System.Reflection;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public static class LinkSceneFlow
{
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play mode before linking scenes.");

        string[] paths = { "Assets/Scenes/Opening.unity", "Assets/Scenes/StageOne.unity", "Assets/Scenes/Day2.unity" };
        foreach (string path in paths)
            if (!EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path))
                throw new InvalidOperationException("Enable the scene in Build Profiles: " + path);

        Scene original = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(paths[1]);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(paths[1], OpenSceneMode.Additive);

        try
        {
            var roots = scene.GetRootGameObjects();
            var progress = roots.SelectMany(r => r.GetComponentsInChildren<LevelProgressController>(true)).Single();
            var flow = roots.SelectMany(r => r.GetComponentsInChildren<SceneFlowManager>(true)).SingleOrDefault();
            if (flow == null)
            {
                var manager = new GameObject("Scene Flow Manager");
                SceneManager.MoveGameObjectToScene(manager, scene);
                flow = manager.AddComponent<SceneFlowManager>();
            }

            var settings = new SerializedObject(flow);
            settings.FindProperty("gameplayScene").stringValue = paths[2];
            settings.ApplyModifiedProperties();

            var completed = (UnityEvent)typeof(LevelProgressController)
                .GetField("onCompleted", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(progress);
            bool connected = Enumerable.Range(0, completed.GetPersistentEventCount())
                .Any(i => completed.GetPersistentTarget(i) == flow && completed.GetPersistentMethodName(i) == nameof(SceneFlowManager.LoadGameplay));
            if (!connected) UnityEventTools.AddPersistentListener(completed, flow.LoadGameplay);
            EditorUtility.SetDirty(progress);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save StageOne.");
            return "Saved StageOne: elevator exit -> On Completed -> SceneFlowManager.LoadGameplay -> Day2. Opening already loads StageOne; all three scenes are enabled in Build Profiles.";
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
            if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
        }
    }
}
