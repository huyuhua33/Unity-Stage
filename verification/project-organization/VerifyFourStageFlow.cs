using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

public static class VerifyFourStageFlow
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private static Keyboard keyboard;

    public static async Task<string> RunFromOpening()
    {
        Require(EditorApplication.isPlaying, "Enter Play mode before verifying scene flow.");
        AsyncOperation load = SceneManager.LoadSceneAsync(GameStages.Path(GameStage.Intro));
        while (!load.isDone) await Task.Delay(10);
        return await Run();
    }

    public static async Task<string> Run()
    {
        var checks = new List<string>();
        var loads = new List<string>();
        var errors = new List<string>();
        Application.LogCallback log = (message, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message);
        };
        UnityAction<Scene, LoadSceneMode> loaded = (scene, mode) => loads.Add(scene.name);
        Application.logMessageReceived += log;
        SceneManager.sceneLoaded += loaded;
        var originalKeyboard = Keyboard.current;
        var originalInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        try
        {
            Require(EditorApplication.isPlaying && SceneManager.GetActiveScene().path == GameStages.Path(GameStage.Intro), "Normal Play did not start Opening.");
            var intro = UnityEngine.Object.FindAnyObjectByType<IntroStage>();
            Require(intro != null && intro.CurrentPhase == IntroStage.Phase.Intro, "Intro did not begin automatically.");
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("StageFlowVerificationKeyboard");
            await Until(() => intro.CurrentPhase == IntroStage.Phase.Title, "automatic intro timeline to title");
            float titleAt = Time.time;
            await Until(() => Time.time - titleAt > 0.3f, "title input grace period");
            Require(SceneManager.GetActiveScene().name == "Opening", "The title did not wait for input.");
            checks.Add("Normal Play starts the intro automatically and the title waits for input.");

            await Press(Key.R);
            await Stage(GameStage.Day1);
            CheckGameplay();
            Require(loads.SequenceEqual(new[] { "Day1" }), "Title loaded an unexpected scene.");
            checks.Add("A real Input System R key press at the title starts Day1 (the replay key obeys any-key start).");

            var progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
            progress.Respawn();
            await Frames(3);
            Require(SceneManager.GetActiveScene().name == "Day1", "Respawn advanced the day.");
            EnterExit(progress);
            await Stage(GameStage.Day2);
            CheckGameplay();
            checks.Add("Day1's real elevator trigger loads Day2; respawn stays in Day1.");
            EnterExit(UnityEngine.Object.FindAnyObjectByType<LevelProgressController>());
            await Stage(GameStage.Day3);
            CheckGameplay();
            Require(loads.SequenceEqual(new[] { "Day1", "Day2", "Day3" }), "Unexpected progression: " + string.Join(", ", loads));
            Require(SceneManager.sceneCount == 1, "Earlier stage scenes were left loaded.");
            checks.Add("Day2's real street exit loads Day3; each stage has one active player and camera.");

            progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
            var completion = (UnityEvent)typeof(LevelProgressController).GetField("onCompleted", Fields).GetValue(progress);
            int count = 0;
            completion.AddListener(() => count++);
            UnityEngine.Object.FindAnyObjectByType<Day3Route>().EnterRoom("");
            progress.Complete();
            Require(count == 1 && Get<GameObject>(progress, "completionBanner").activeSelf, "Day3 completion did not remain terminal or fired twice.");
            checks.Add("Day3 keeps its completion screen and completion invokes once.");

            await Jump(Key.F2, GameStage.Day1);
            await Jump(Key.F3, GameStage.Day2);
            await Jump(Key.F4, GameStage.Day3);
            await Jump(Key.F1, GameStage.Intro);
            intro = UnityEngine.Object.FindAnyObjectByType<IntroStage>();
            Require(intro.CurrentPhase == IntroStage.Phase.Intro, "Jumping to Intro did not replay its opening.");
            intro.SkipToTitle();
            titleAt = Time.time;
            await Until(() => Time.time - titleAt > 0.3f, "title input grace period");
            await Jump(Key.F4, GameStage.Day3);
            Require(loads.Last() == "Day3", "The title's any-key handler overrode the stage shortcut.");
            checks.Add("F1–F4 jump to Intro/D1/D2/D3, including from completion and title screens, with one shortcut controller.");

            StagePlayMode.Play(GameStage.Day2);
            await Stage(GameStage.Day2);
            CheckGameplay();
            checks.Add("Stage Launcher can change stage while Play mode is running.");
            Require(errors.Count == 0, "Runtime errors: " + string.Join("\n", errors));
            checks.Add("No runtime errors or exceptions during progression and stage jumps.");
            Write(true, checks, "");
            return string.Join("\n", checks);
        }
        catch (Exception error)
        {
            Write(false, checks, error.ToString());
            throw;
        }
        finally
        {
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
            InputSystem.settings.editorInputBehaviorInPlayMode = originalInputBehavior;
            Application.logMessageReceived -= log;
            SceneManager.sceneLoaded -= loaded;
        }
    }

    private static async Task Jump(Key key, GameStage stage)
    {
        await Press(key);
        await Stage(stage);
        Require(UnityEngine.Object.FindObjectsByType<StageJumpShortcuts>().Length == 1, "Duplicate shortcut controllers.");
        if (stage != GameStage.Intro) CheckGameplay();
    }

    private static async Task Press(Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        keyboard.MakeCurrent();
        await Frames(2);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        await Frames(2);
    }

    private static void EnterExit(LevelProgressController progress)
    {
        var exit = UnityEngine.Object.FindObjectsByType<LevelTrigger>().Single(z => Get<LevelTrigger.Kind>(z, "kind") == LevelTrigger.Kind.Exit);
        progress.GetComponent<PlatformerMotor>().Respawn(exit.GetComponent<BoxCollider2D>().bounds.center);
        Physics2D.SyncTransforms();
    }

    private static void CheckGameplay()
    {
        var players = UnityEngine.Object.FindObjectsByType<LevelProgressController>();
        Require(players.Length == 1 && players[0].GetComponent<PlatformerMotor>().enabled, "Expected one active player.");
        Require(UnityEngine.Object.FindObjectsByType<Camera>().Count(c => c.isActiveAndEnabled) == 1, "Expected one active camera.");
        Require(UnityEngine.Object.FindObjectsByType<AudioListener>().Count(a => a.isActiveAndEnabled) <= 1, "Duplicate audio listeners.");
    }

    private static async Task Stage(GameStage stage)
    {
        await Until(() => SceneManager.GetActiveScene().path == GameStages.Path(stage) && !SceneFlowManager.IsLoading, "load " + stage);
        await Frames(3);
    }

    private static async Task Frames(int count)
    {
        int target = Time.frameCount + count;
        await Until(() => Time.frameCount >= target, "advancing game frames");
    }

    private static async Task Until(Func<bool> condition, string label)
    {
        double deadline = EditorApplication.timeSinceStartup + 18;
        while (!condition())
        {
            Require(EditorApplication.isPlaying && EditorApplication.timeSinceStartup < deadline, "Timed out waiting for " + label);
            await Task.Delay(30);
        }
    }

    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Fields).GetValue(target);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Write(bool passed, List<string> checks, string error) => File.WriteAllText("verification/project-organization/scene-flow/play-verification.json", JsonUtility.ToJson(new Report { passed = passed, checks = checks.ToArray(), error = error }, true));
    [Serializable] private sealed class Report { public bool passed; public string[] checks; public string error; }
}
