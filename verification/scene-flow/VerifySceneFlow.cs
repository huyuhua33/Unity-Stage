using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public static class VerifySceneFlow
{
    private const string Key = "OMDB.SceneFlowVerification.";
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Prepare()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Stop Play mode first.");
        SessionState.SetString(Key + "StartScene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Opening.unity");
        return "Next Play session starts at Opening; the current edit scene remains loaded and will be restored after testing.";
    }

    public static string Restore()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Stop the verification Play session first.");
        string original = SessionState.GetString(Key + "StartScene", "");
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(original) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(original);
        SessionState.EraseString(Key + "StartScene");
        return "Restored Play mode start scene. Active edit scene: " + SceneManager.GetActiveScene().path;
    }

    public static async Task<string> Run()
    {
        var checks = new List<string>();
        var loaded = new List<string>();
        var errors = new List<string>();
        Application.LogCallback log = (message, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                errors.Add(message);
        };
        UnityEngine.Events.UnityAction<Scene, LoadSceneMode> sceneLoaded = (scene, mode) => loaded.Add(scene.name);
        Application.logMessageReceived += log;
        SceneManager.sceneLoaded += sceneLoaded;
        try
        {
            Require(EditorApplication.isPlaying, "Enter Play mode from Opening first.");
            Require(SceneManager.GetActiveScene().name == "Opening", "Expected Opening.");
            int frame = Time.frameCount;
            await Until(() => Time.frameCount >= frame + 3, "Opening player loop");
            checks.Add("Player loop advances in Play mode.");

            var intro = UnityEngine.Object.FindAnyObjectByType<IntroStage>();
            Require(intro != null, "Opening intro is missing.");
            intro.SkipToTitle();
            Require(intro.CurrentPhase == IntroStage.Phase.Title, "Esc/skip route did not reach the title.");
            intro.BeginGameplay();
            intro.BeginGameplay();
            await Until(() => SceneManager.GetActiveScene().name == "StageOne", "Opening -> StageOne");
            await Frames(3);
            Require(loaded.Count(n => n == "StageOne") == 1, "Repeated start requests loaded StageOne more than once.");
            CheckScene("StageOne");
            checks.Add("Opening title loads StageOne once, including repeated start requests.");

            var progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
            progress.Respawn();
            await Frames(3);
            Require(SceneManager.GetActiveScene().name == "StageOne", "Respawn incorrectly advanced the day.");
            checks.Add("Day 1 respawn stays in Day 1.");
            EnterExit(progress);
            await Until(() => SceneManager.GetActiveScene().name == "Day2", "StageOne elevator -> Day2");
            await Frames(5);
            CheckScene("Day2");
            Require(loaded.SequenceEqual(new[] { "StageOne", "Day2" }), "Unexpected scene load sequence: " + string.Join(", ", loaded));
            Require(!SceneManager.GetSceneByName("StageOne").isLoaded && !SceneManager.GetSceneByName("Opening").isLoaded,
                "Previous scenes were left loaded.");
            checks.Add("The real Day 1 elevator trigger loads Day2 with one active player and camera; previous scenes unload.");

            progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
            int completions = 0;
            var completed = Get<UnityEvent>(progress, "onCompleted");
            completed.AddListener(() => completions++);
            EnterExit(progress);
            await Until(() => Get<GameObject>(progress, "completionBanner").activeSelf, "Day2 exit completion");
            progress.Complete();
            Require(completions == 1, "Completion was invoked more than once.");
            Require(SceneManager.GetActiveScene().name == "Day2", "Day2 should retain its terminal completion screen.");
            checks.Add("Day2's real exit shows its completion banner and completion fires once.");

            typeof(LevelProgressController).GetMethod("Restart", Fields).Invoke(progress, null);
            Require(progress.GetComponent<PlatformerMotor>().enabled && !Get<GameObject>(progress, "completionBanner").activeSelf,
                "Day2 restart did not restore the player.");
            progress.Complete();
            Require(completions == 2, "Completion did not reset after restart.");
            checks.Add("Restart restores the stage and permits the next completion.");
            Require(errors.Count == 0, "Runtime errors: " + string.Join("\n", errors));
            checks.Add("No runtime errors or exceptions during the sequence.");
            File.WriteAllText("verification/scene-flow/play-verification.json",
                JsonUtility.ToJson(new Report { passed = true, checks = checks.ToArray() }, true));
            return string.Join("\n", checks);
        }
        catch (Exception error)
        {
            File.WriteAllText("verification/scene-flow/play-verification.json",
                JsonUtility.ToJson(new Report { passed = false, checks = checks.ToArray(), error = error.ToString() }, true));
            throw;
        }
        finally
        {
            Application.logMessageReceived -= log;
            SceneManager.sceneLoaded -= sceneLoaded;
        }
    }

    private static void EnterExit(LevelProgressController progress)
    {
        var exit = UnityEngine.Object.FindObjectsByType<LevelTrigger>()
            .Single(z => Get<LevelTrigger.Kind>(z, "kind") == LevelTrigger.Kind.Exit);
        progress.GetComponent<PlatformerMotor>().Respawn(exit.GetComponent<BoxCollider2D>().bounds.center);
        Physics2D.SyncTransforms();
    }

    private static void CheckScene(string name)
    {
        Require(SceneManager.GetActiveScene().name == name, "Unexpected active scene.");
        var players = UnityEngine.Object.FindObjectsByType<LevelProgressController>();
        Require(players.Length == 1 && players[0].GetComponent<PlatformerMotor>().enabled, "Expected one active player.");
        Require(UnityEngine.Object.FindObjectsByType<Camera>().Count(c => c.isActiveAndEnabled) == 1,
            "Expected one active camera.");
        Require(UnityEngine.Object.FindObjectsByType<AudioListener>().Count(a => a.isActiveAndEnabled) <= 1,
            "Multiple audio listeners survived a transition.");
    }

    private static async Task Frames(int count)
    {
        int target = Time.frameCount + count;
        await Until(() => Time.frameCount >= target, "advancing frames");
    }

    private static async Task Until(Func<bool> condition, string label)
    {
        double deadline = EditorApplication.timeSinceStartup + 15;
        while (!condition())
        {
            Require(EditorApplication.isPlaying && EditorApplication.timeSinceStartup < deadline, "Timed out waiting for " + label);
            await Task.Delay(40);
        }
    }

    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Fields).GetValue(target);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    [Serializable] private sealed class Report { public bool passed; public string[] checks; public string error; }
}
