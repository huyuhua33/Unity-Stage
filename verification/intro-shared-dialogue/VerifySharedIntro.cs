using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OverMyDeadBody;
using OverMyDeadBody.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifySharedIntro
{
    const string Root = "verification/intro-shared-dialogue/";
    static readonly List<string> checks = new();
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks.Add(message);
    }
    static void Write(string file, object value) => File.WriteAllText(Root + file,
        JsonConvert.SerializeObject(value, Formatting.Indented));
    static async Task Until(Func<bool> condition, double seconds = 8)
    {
        double deadline = EditorApplication.timeSinceStartup + seconds;
        while (!condition())
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Timed out waiting for intro state.");
            await Task.Delay(15);
        }
    }
    static async Task Wait(float seconds = .08f)
    {
        double end = Time.realtimeSinceStartupAsDouble + seconds;
        int frame = Time.frameCount;
        await Until(() => Time.realtimeSinceStartupAsDouble >= end && Time.frameCount > frame, seconds + 8);
    }
    static async Task Press(Keyboard keyboard, Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        await Wait();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        await Wait();
    }
    static async Task Press(Gamepad pad, GamepadButton button)
    {
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
        await Wait();
        InputSystem.QueueStateEvent(pad, new GamepadState());
        await Wait();
    }
    static async Task Click(Mouse mouse)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        await Wait();
        InputSystem.QueueStateEvent(mouse, new MouseState());
        await Wait();
    }
    static async Task ReadLine(NarrativePlayer player)
    {
        int step = player.StepIndex;
        for (int i = 0; i < 30 && player.IsPlaying && player.StepIndex == step; i++)
        {
            player.Advance();
            await Wait(.04f);
        }
        await Wait();
    }
    static async Task<IntroStage> Load(string path)
    {
        var load = EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
        await Until(() => load.isDone);
        await Wait(.2f);
        var stage = Object.FindAnyObjectByType<IntroStage>();
        await Until(() => stage.DialoguePlayer.StepIndex == 1);
        return stage;
    }

    public static string InstallAndPrepare()
    {
        if (EditorApplication.isPlaying) throw new Exception("Requires Edit Mode.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        if (setup.Any(s => SceneManager.GetSceneByPath(s.path).isDirty)) throw new Exception("Open scene has unsaved edits.");
        Directory.CreateDirectory(Root);
        Write("editor-before.json", new {
            scenes = setup,
            startScene = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
            background = Application.runInBackground,
            inputBackground = InputSystem.settings.backgroundBehavior.ToString(),
            inputEditor = InputSystem.settings.editorInputBehaviorInPlayMode.ToString()
        });
        StoryNarrativeInstaller.SyncDialogueData();
        StoryNarrativeInstaller.InstallOpening();
        checks.Clear();
        const string path = "Assets/Prefabs/OMDB_InteractiveIntro.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var stage = root.GetComponent<IntroStage>();
            var player = stage.DialoguePlayer;
            Check(player != null && root.GetComponentsInChildren<NarrativePlayer>(true).Length == 1,
                "Intro has exactly one shared NarrativePlayer.");
            Check(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(player.gameObject) == NarrativeInstaller.PrefabPath,
                "Intro nests the same Narrative System prefab used by the gameplay stages.");
            Check(player.GetComponent<NarrativeInput>() != null && player.View.Body.fontSize == 64 && !player.View.Body.enableAutoSizing,
                "Shared input, TMP fixed-size typography and pagination are wired.");
            foreach (string name in new[] { "Dialogue", "Dialogue Frame", "Continue Arrow" })
                Check(!root.transform.Find("Presentation/" + name).gameObject.activeSelf, "Legacy intro UI is inactive: " + name);
            Check(stage.OpeningDialogue.Count == 8 && stage.OpeningDialogue.GetStep(7).cue == "intro.blink" &&
                stage.OpeningDialogue.GetStep(7).waitForCompletion, "Shot and blink cues are authored in the shared sequence.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Write("audit.json", new { passed = true, checks });
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Opening.unity");
        EditorApplication.EnterPlaymode();
        return JsonConvert.SerializeObject(new { passed = true, checks });
    }

    public static async Task<string> Run()
    {
        if (!EditorApplication.isPlaying) throw new Exception("Requires Play Mode.");
        checks.Clear();
        int startFrame = Time.frameCount;
        var background = InputSystem.settings.backgroundBehavior;
        var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        float timeScale = Time.timeScale;
        Keyboard keyboard = null;
        Mouse mouse = null;
        Gamepad pad = null;
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            pad = InputSystem.AddDevice<Gamepad>();
            var stage = Object.FindAnyObjectByType<IntroStage>();
            stage.Replay();
            var player = stage.DialoguePlayer;
            string sourceBefore = EditorJsonUtility.ToJson(stage.OpeningDialogue);
            await Until(() => player.StepIndex == 1);
            Check(ReferenceEquals(player.Sequence, stage.OpeningDialogue) && ReferenceEquals(player.Owner, stage),
                "Opening plays the real shared sequence with intro ownership.");
            await Wait(11.6f);
            Check(stage.CurrentPhase == IntroStage.Phase.Intro && player.StepIndex == 1 && stage.background.sprite == stage.shots[0],
                "Waiting beyond the old automatic title deadline does not advance dialogue or shots.");

            // A slow typing rate makes reveal/advance assertions independent of machine speed.
            typeof(DialogueView).GetField("charactersPerSecond", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player.View, 1f);
            player.View.Show("吉米", stage.OpeningDialogue.GetStep(1).text);
            await Press(keyboard, Key.Enter);
            Check(player.StepIndex == 1 && player.View.IsRevealed, "Enter reveals the current page without advancing twice.");
            await Press(keyboard, Key.Enter);
            Check(player.StepIndex == 3 && stage.background.sprite == stage.shots[1], "Second Enter advances once and runs the next shot cue.");
            await Press(keyboard, Key.Space);
            Check(player.StepIndex == 3 && player.View.IsRevealed, "Space uses shared reveal behavior.");
            await Press(keyboard, Key.Space);
            Check(player.StepIndex == 5 && stage.background.sprite == stage.shots[2], "Second Space advances to the third shot.");
            await Click(mouse);
            Check(player.StepIndex == 5 && player.View.IsRevealed, "Mouse click reveals without double advancement.");
            await Click(mouse);
            Check(player.StepIndex == 6 && stage.blinkFrame.Amount == 0f, "Mouse advances to the final line with eyes still open.");
            await Press(pad, GamepadButton.South);
            Check(player.StepIndex == 6 && player.View.IsRevealed && stage.blinkFrame.Amount == 0f,
                "Gamepad south reveals the final line before the blink.");
            await Press(pad, GamepadButton.South);
            Check(player.WaitingCue == "intro.blink" && stage.CurrentPhase == IntroStage.Phase.Intro,
                "Acknowledging the final line starts the waiting blink cue.");
            player.Advance();
            Check(player.WaitingCue == "intro.blink", "Advance cannot skip the waiting animation cue.");
            await Until(() => stage.CurrentPhase == IntroStage.Phase.Title);
            Check(!player.IsPlaying && stage.title.gameObject.activeSelf && stage.prompt.gameObject.activeSelf && stage.blinkFrame.Amount == 0,
                "Completed blink reaches the lit title and clears dialogue and iris state.");

            stage.Replay();
            await Until(() => player.StepIndex == 1);
            await Press(keyboard, Key.Escape);
            Check(stage.CurrentPhase == IntroStage.Phase.Title && !player.IsPlaying, "Escape cancels through shared input and skips to title.");
            stage.Replay();
            await Until(() => player.StepIndex == 1);
            await Press(pad, GamepadButton.East);
            Check(stage.CurrentPhase == IntroStage.Phase.Title && !player.IsPlaying, "Gamepad east cancels through the same input system.");

            stage.Replay();
            await Until(() => player.StepIndex == 1);
            player.View.Show("吉米", string.Concat(Enumerable.Repeat("沿著這條路，快點回家吧。", 25)));
            Check(player.View.HasNextPage, "Long intro lines paginate in the shared fixed-size TMP view.");
            await Press(keyboard, Key.Enter);
            int firstPage = player.View.Body.pageToDisplay;
            await Press(keyboard, Key.Enter);
            Check(player.StepIndex == 1 && player.View.Body.pageToDisplay == firstPage + 1,
                "A complete page advances to its next page before the next sequence step.");
            await Press(keyboard, Key.R);
            Check(player.StepIndex == 1 && player.View.Body.pageToDisplay == 1 && stage.background.sprite == stage.shots[0],
                "R replays from the first line and resets pagination and shot state.");

            stage.keyboardControl = false;
            stage.Replay();
            await Until(() => player.StepIndex == 1);
            stage.Advance();
            await Wait();
            Check(player.StepIndex == 1 && player.View.IsRevealed, "External Advance uses the same reveal action.");
            stage.Advance();
            await Wait();
            Check(player.StepIndex == 3, "External Advance continues through the shared player.");
            stage.enabled = false;
            Check(!player.IsPlaying && stage.blinkFrame.Amount == 0, "Disabling intro cancels owned dialogue and resets transient effects.");
            stage.enabled = true;
            await Until(() => player.StepIndex == 1);
            Check(stage.CurrentPhase == IntroStage.Phase.Intro, "Re-enabling intro cleanly replays the sequence.");
            Check(EditorJsonUtility.ToJson(stage.OpeningDialogue) == sourceBefore, "Runtime playback leaves authored sequence data unchanged.");

            // Verify the portable demo also receives the nested system, then the real scene link.
            stage = await Load("Assets/Scenes/IntroDemo.unity");
            stage.keyboardControl = false;
            stage.SkipToTitle();
            stage.BeginGameplay();
            player = stage.DialoguePlayer;
            await Until(() => player.StepIndex == 0);
            Check(stage.CurrentPhase == IntroStage.Phase.Play && player.Sequence.name == "intro.preview",
                "IntroDemo wake-up dialogue also uses the shared player.");
            await ReadLine(player);
            Check(!player.IsPlaying, "Demo wake-up dialogue completes normally.");

            stage = await Load("Assets/Scenes/Opening.unity");
            stage.SkipToTitle();
            await Wait(.25f);
            stage.Advance();
            await Until(() => SceneManager.GetActiveScene().name == "Day1");
            await Wait(.3f);
            var story = Object.FindAnyObjectByType<Day1Narrative>();
            Check(story != null && story.Player.IsPlaying && story.Player.Sequence.name == "day1.arrival",
                "Opening title continues into Day1 and its existing shared arrival dialogue.");
            Write("play-verification.json", new { passed = true, startFrame, endFrame = Time.frameCount, checks,
                limitations = "Synthetic keyboard, mouse and gamepad input; desktop hardware focus and a full level playthrough are not covered." });
            return JsonConvert.SerializeObject(new { passed = true, count = checks.Count, startFrame, endFrame = Time.frameCount });
        }
        catch (Exception e)
        {
            Write("play-verification.json", new { passed = false, startFrame, endFrame = Time.frameCount, checks, error = e.ToString() });
            throw;
        }
        finally
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (pad != null) InputSystem.RemoveDevice(pad);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
            Time.timeScale = timeScale;
        }
    }

    public static string Restore()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode before restoring.");
        var before = JObject.Parse(File.ReadAllText(Root + "editor-before.json"));
        var setup = before["scenes"].ToObject<SceneSetup[]>();
        if (!EditorSceneManager.GetSceneManagerSetup().Select(s => s.path).SequenceEqual(setup.Select(s => s.path)))
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        string startScene = (string)before["startScene"];
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(startScene) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(startScene);
        Application.runInBackground = (bool)before["background"];
        var result = new { playing = EditorApplication.isPlaying, scenes = EditorSceneManager.GetSceneManagerSetup(),
            dirty = Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty),
            startScene = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
            inputBackground = InputSystem.settings.backgroundBehavior.ToString(),
            inputEditor = InputSystem.settings.editorInputBehaviorInPlayMode.ToString(),
            autoTick = "Already enabled before this task; left enabled at 16ms." };
        Write("editor-restored.json", result);
        return JsonConvert.SerializeObject(result);
    }
}
