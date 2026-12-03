using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using OverMyDeadBody.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyTutorial
{
    private const string Root = "verification/first-drink-tutorial/";
    private static readonly List<string> checks = new();
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        checks.Add(message);
    }
    private static async Task Wait(float seconds)
    {
        double until = Time.realtimeSinceStartupAsDouble + seconds;
        int frame = Time.frameCount;
        double timeout = EditorApplication.timeSinceStartup + seconds + 8;
        do
        {
            if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Player loop stalled.");
            await Task.Delay(12);
        } while (Time.realtimeSinceStartupAsDouble < until || Time.frameCount <= frame);
    }
    private static async Task Until(Func<bool> condition, float seconds = 8)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        while (!condition())
        {
            if (EditorApplication.timeSinceStartup > until) throw new Exception("Timed out waiting for tutorial condition.");
            await Task.Delay(12);
        }
    }
    private static void Advance(NarrativePlayer player)
    {
        if (player.IsPlaying && player.StepIndex >= 0 && player.Sequence.GetStep(player.StepIndex).IsLine)
            player.Advance();
    }
    private static async Task Drain(NarrativePlayer player)
    {
        double until = EditorApplication.timeSinceStartup + 12;
        while (player.IsPlaying)
        {
            Advance(player);
            if (EditorApplication.timeSinceStartup > until) throw new Exception("Story stalled at " + player.WaitingCue);
            await Wait(0.025f);
        }
    }
    private static async Task Press(Keyboard keyboard, Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        await Wait(0.06f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        await Wait(0.06f);
    }
    private static void Report(object value) => File.WriteAllText(Root + "play-verification.json", JsonConvert.SerializeObject(value, Formatting.Indented));

    public static string Prepare()
    {
        var scenes = EditorSceneManager.GetSceneManagerSetup();
        if (EditorApplication.isPlaying || scenes.Any(s => SceneManager.GetSceneByPath(s.path).isDirty)) throw new Exception("Requires saved Edit Mode scenes.");
        File.WriteAllText(Root + "editor-before.json", JsonConvert.SerializeObject(new {
            scenes, startScene = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
            background = Application.runInBackground,
            inputBackground = InputSystem.settings.backgroundBehavior.ToString(),
            inputEditor = InputSystem.settings.editorInputBehaviorInPlayMode.ToString()
        }, Formatting.Indented));
        StagePlayMode.Play(GameStage.Day2);
        return "Started Day2 for first-drink tutorial verification.";
    }

    public static async Task<string> Run()
    {
        checks.Clear();
        int startFrame = Time.frameCount;
        var background = InputSystem.settings.backgroundBehavior;
        var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = null;
        Mouse mouse = null;
        var story = Object.FindAnyObjectByType<Day2Narrative>();
        var tutorial = Object.FindAnyObjectByType<FirstDrinkTutorial>();
        var player = story.Player;
        var actor = story.Actor;
        var body = actor.GetComponent<Rigidbody2D>();
        var input = actor.GetComponent<PlatformerInput>();
        var character = actor.GetComponent<CharacterAbilityController>();
        var device = actor.GetComponent<PlayerInput>();
        var camera = Camera.main;
        var room = camera.GetComponent<RoomCameraController>();
        var visual = actor.GetComponentInChildren<RunnerAnimator>();
        float gravity = body.gravityScale;
        Vector3 scale = visual.transform.localScale;
        int launches = 0;
        Action<AbilityFxEvent> onFart = fx => { if (fx.Cue == AbilityFxCues.Fart) launches++; };
        character.FxRequested += onFart;
        try
        {
            Check(EditorApplication.isPlaying && SceneManager.GetActiveScene().name == "Day2", "Starts in real Day2 Play Mode.");
            Check(tutorial.LandingPlatform.name == "Training Left", "Tutorial targets the existing first raised platform.");
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            device.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
            await Until(() => player.IsPlaying);
            await Drain(player);
            await Wait(0.15f);
            float normalSize = camera.orthographicSize;
            var bottle = Object.FindObjectsByType<Day3Bottle>().OrderBy(b => b.transform.position.x).First();
            input.SetOverride(true);
            input.Feed(1, false);
            await Until(() => story.CurrentEntry == "day2.first-bottle");
            input.SetOverride(false);
            Check(bottle.IsTaken && character.Grade == 1, "Walking into Beer 01 starts the tutorial through real pickup contact.");
            Check(!input.enabled && actor.HasMotionControl, "Tutorial holds normal gameplay input and movement.");
            await Until(() =>
            {
                if (tutorial.CurrentPhase == FirstDrinkTutorial.Phase.Drinking) return true;
                Advance(player);
                return false;
            });
            await Press(keyboard, Key.K);
            Check(launches == 0, "A K press during drinking does not launch or buffer a fart.");
            var phases = new HashSet<FirstDrinkTutorial.Phase>();
            double timeout = EditorApplication.timeSinceStartup + 10;
            while (!tutorial.WaitingForPress)
            {
                phases.Add(tutorial.CurrentPhase);
                if (EditorApplication.timeSinceStartup >= timeout) throw new Exception("Tutorial did not reach its input prompt.");
                await Wait(0.03f);
            }
            Check(phases.Contains(FirstDrinkTutorial.Phase.Changing) && phases.Contains(FirstDrinkTutorial.Phase.Straining), "Body-change and sustained strain phases both play before the prompt.");
            Check(camera.orthographicSize < normalSize * 0.65f && !room.enabled, "Camera smoothly focuses on the character during teaching.");
            float waitingX = actor.Position.x;
            await Wait(1.2f);
            Check(tutorial.WaitingForPress && launches == 0 && Mathf.Abs(actor.Position.x - waitingX) < 0.03f, "Prompt keeps waiting without auto-farting or moving the player.");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Root + "waiting-for-k.png"));
            await Wait(0.12f);
            await Press(keyboard, Key.Space);
            await Press(keyboard, Key.J);
            Check(tutorial.WaitingForPress && launches == 0, "Space and J cannot satisfy the real K teaching gate.");
            await Press(keyboard, Key.K);
            await Until(() => tutorial.CurrentPhase == FirstDrinkTutorial.Phase.Flying);
            Check(launches == 1, "One fresh bound K press performs exactly one real fart action.");
            float flightCameraX = camera.transform.position.x;
            await Wait(0.8f);
            Check(camera.transform.position.x > flightCameraX + 0.2f, "Focused camera follows the real airborne character toward the platform.");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Root + "flight.png"));
            await Until(() => tutorial.CurrentPhase == FirstDrinkTutorial.Phase.Landing, 6);
            Check(actor.IsGrounded && Mathf.Abs(actor.GetComponent<Collider2D>().bounds.min.y - tutorial.LandingPlatform.bounds.max.y) < 0.15f,
                "Real 2D physics lands on top of Training Left.");
            Check(Mathf.Approximately(body.gravityScale, gravity) && character.Grade == 0, "Landing restores gravity and the normal K action spends one bottle.");
            await Until(() => tutorial.CurrentPhase == FirstDrinkTutorial.Phase.Idle);
            await Until(() =>
            {
                if (!player.IsPlaying || player.Sequence.GetStep(player.StepIndex).kind == NarrativeSequence.StepKind.Card)
                    return true;
                Advance(player);
                return false;
            });
            var card = player.View;
            Check(player.IsPlaying && card.name == "Fart Skill Card" && card.GetComponent<CanvasGroup>().alpha == 1f,
                "The first-bottle lesson ends on its visible skill card.");
            var sober = InputSystem.actions.FindAction("Player/Sober", true);
            int keyIndex = Enumerable.Range(0, sober.bindings.Count)
                .First(i => sober.bindings[i].path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase));
            string keyLabel = sober.GetBindingDisplayString(keyIndex);
            Check(!string.IsNullOrEmpty(keyLabel) && card.Body.text == $"有酒時按 {keyLabel} 放屁\n消耗一瓶酒，向上噴射",
                "The card shows the current keyboard binding and the one-bottle cost.");
            var illustration = card.transform.Find("Skill Icon").GetComponent<UnityEngine.UI.Image>();
            Sprite firstFrame = illustration.sprite;
            await Until(() => illustration.sprite != firstFrame);
            Check(AssetDatabase.GetAssetPath(illustration.sprite).StartsWith("Assets/Art/Characters/Protagonist/Fart/"),
                "The skill card animates Jim's fart frames.");
            Check(actor.HasMotionControl && !input.enabled, "The card waits for confirmation before restoring movement.");
            await Drain(player);
            await Wait(0.1f);
            Check(story.HasCompleted("day2.first-bottle") && input.enabled && !actor.HasMotionControl && room.enabled,
                "Completed tutorial restores input, movement and the normal room camera.");
            Check(Vector3.Distance(scale, visual.transform.localScale) < 0.001f && Mathf.Abs(camera.orthographicSize - normalSize) < 0.01f,
                "Visual scale and normal framing are restored.");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Root + "landed.png"));
            story.Request("day2.first-bottle");
            await Wait(0.15f);
            Check(!player.IsPlaying, "The completed first-bottle tutorial does not repeat on another request.");

            // Restart re-enables this lesson; cancellation and death must release every temporary owner.
            character.FxRequested -= onFart;
            Object.FindAnyObjectByType<SimpleGameMenu>(FindObjectsInactive.Include).RestartLevel();
            await Until(() => story == null && !SceneFlowManager.IsLoading);
            story = Object.FindAnyObjectByType<Day2Narrative>();
            tutorial = Object.FindAnyObjectByType<FirstDrinkTutorial>();
            player = story.Player;
            actor = story.Actor;
            body = actor.GetComponent<Rigidbody2D>();
            input = actor.GetComponent<PlatformerInput>();
            character = actor.GetComponent<CharacterAbilityController>();
            device = actor.GetComponent<PlayerInput>();
            device.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
            room = Camera.main.GetComponent<RoomCameraController>();
            visual = actor.GetComponentInChildren<RunnerAnimator>();
            character.FxRequested += onFart;
            await Until(() => story.CurrentEntry == "day2.arrival");
            await Drain(player);
            Check(!story.HasCompleted("day2.first-bottle"), "Full-stage restart makes the first-bottle lesson available again.");
            input.SetOverride(true); input.Feed(1, false);
            await Until(() => story.CurrentEntry == "day2.first-bottle");
            input.SetOverride(false);
            await Until(() => { Advance(player); return tutorial.WaitingForPress; });
            player.Cancel();
            await Wait(0.1f);
            Check(input.enabled && !actor.HasMotionControl && room.enabled && tutorial.CurrentPhase == FirstDrinkTutorial.Phase.Idle,
                "Cancelling while waiting cleans up camera, prompt, strain and movement ownership.");
            Check(Mathf.Approximately(body.gravityScale, gravity) && Vector3.Distance(scale, visual.transform.localScale) < 0.001f,
                "Cancellation restores original physics and visual transforms.");

            var sequence = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(StoryNarrativeInstaller.SequencePath("day2.first-bottle"));
            Check(player.TryPlay(sequence, actor, tutorial), "An unfinished teaching sequence can be retried.");
            await Until(() => { Advance(player); return tutorial.WaitingForPress; });
            await Press(keyboard, Key.K);
            await Until(() => body.gravityScale < gravity - 0.1f);
            actor.Respawn(new Vector2(1.25f, 2.02f));
            await Wait(0.12f);
            Check(!player.IsPlaying && input.enabled && !actor.HasMotionControl && room.enabled && character.ActiveSkillId == null,
                "Respawn during guided flight cancels the sequence and releases its skill and movement.");
            Check(Mathf.Approximately(body.gravityScale, gravity) && Vector3.Distance(scale, visual.transform.localScale) < 0.001f,
                "Respawn restores original gravity and visual scale even in midflight.");
            Report(new { passed = true, startFrame, endFrame = Time.frameCount, count = checks.Count, checks,
                limitations = "Synthetic Input System keyboard events and real pickup/platform collisions; physical desktop keyboard focus and a full level playthrough are not covered." });
            return JsonConvert.SerializeObject(new { passed = true, count = checks.Count, launches });
        }
        catch (Exception error)
        {
            Report(new { passed = false, startFrame, endFrame = Time.frameCount, checks, phase = tutorial.CurrentPhase.ToString(),
                position = actor.Position.ToString(), velocity = body.linearVelocity.ToString(), grade = character.Grade, launches, error = error.ToString() });
            throw;
        }
        finally
        {
            if (player != null) player.Cancel();
            if (character != null) character.FxRequested -= onFart;
            if (input != null) input.SetOverride(false);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
        }
    }
}
