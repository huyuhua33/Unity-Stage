using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public static class RestoreTutorial
{
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop the test Play session first.");
        var original = JObject.Parse(File.ReadAllText("verification/first-drink-tutorial/editor-before.json"));
        var setup = original["scenes"].ToObject<SceneSetup[]>();
        if (!EditorSceneManager.GetSceneManagerSetup().Select(s => s.path).SequenceEqual(setup.Select(s => s.path)))
        {
            if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new Exception("Unexpected unsaved edit scene; refusing to replace it.");
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>((string)original["startScene"]);
        Application.runInBackground = (bool)original["background"];
        InputSystem.settings.backgroundBehavior = (InputSettings.BackgroundBehavior)Enum.Parse(typeof(InputSettings.BackgroundBehavior), (string)original["inputBackground"]);
        InputSystem.settings.editorInputBehaviorInPlayMode = (InputSettings.EditorInputBehaviorInPlayMode)Enum.Parse(typeof(InputSettings.EditorInputBehaviorInPlayMode), (string)original["inputEditor"]);
        var result = new {
            playing = EditorApplication.isPlaying,
            scenes = EditorSceneManager.GetSceneManagerSetup(),
            dirty = Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty),
            startScene = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
            Application.runInBackground,
            inputBackground = InputSystem.settings.backgroundBehavior.ToString(),
            inputEditor = InputSystem.settings.editorInputBehaviorInPlayMode.ToString(),
            autoTick = "Already enabled before this task; left enabled."
        };
        var json = JsonConvert.SerializeObject(result, Formatting.Indented);
        File.WriteAllText("verification/first-drink-tutorial/editor-restored.json", json);
        return json;
    }
}
