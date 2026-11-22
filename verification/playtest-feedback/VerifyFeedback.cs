using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using DG.Tweening;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using OverMyDeadBody.Editor;
using UniRx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyFeedback
{
    const string Root = "verification/playtest-feedback/";
    static readonly List<string> checks = new();
    static void Check(bool value, string message) { if (!value) throw new Exception(message); checks.Add(message); }
    static async Task Until(Func<bool> condition, float seconds = 7)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (!condition()) { if (EditorApplication.timeSinceStartup > end) throw new Exception("Timed out: " + checks.LastOrDefault()); await Task.Delay(15); }
    }
    static async Task Wait(float seconds)
    {
        float end = Time.time + seconds; int frame = Time.frameCount;
        await Until(() => Time.time >= end && Time.frameCount > frame, seconds + 7);
    }
    static async Task Load(string name)
    {
        var op = SceneManager.LoadSceneAsync("Assets/Scenes/" + name + ".unity");
        await Until(() => op.isDone); await Wait(0.15f);
    }
    static T Read<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    static void Jump(PlatformerMotor motor) => ((IObserver<Unit>)motor.GetComponent<PlatformerInput>().JumpPressed).OnNext(Unit.Default);
    static async Task Drain(LevelNarrative story)
    {
        double end = EditorApplication.timeSinceStartup + 20;
        do
        {
            if (story.Player.IsPlaying && story.Player.StepIndex >= 0 && story.Player.Sequence.GetStep(story.Player.StepIndex).kind == NarrativeSequence.StepKind.Dialogue) story.Player.Advance();
            if (EditorApplication.timeSinceStartup > end) throw new Exception("Story stalled: " + story.CurrentEntry + "/" + story.Player.WaitingCue);
            await Wait(0.035f);
        } while (story.Player.IsPlaying || story.CurrentEntry != null);
    }
    static void Place(PlatformerMotor motor, Vector2 position) { motor.Relocate(position); Physics2D.SyncTransforms(); }
    static async Task Grade(CharacterAbilityController actor, int grade)
    {
        await Until(() => !actor.IsWorldPending);
        Check(actor.TrySetGrade(grade), "Accepted grade " + grade);
        await Until(() => actor.WorldGrade == grade && !actor.IsWorldPending);
    }
    public static string Prepare()
    {
        var scenes = EditorSceneManager.GetSceneManagerSetup();
        if (EditorApplication.isPlaying || scenes.Any(s => SceneManager.GetSceneByPath(s.path).isDirty)) throw new Exception("Expected clean edit scenes.");
        File.WriteAllText(Root + "editor-before.json", JsonConvert.SerializeObject(new { scenes, Application.runInBackground, selection = AssetDatabase.GetAssetPath(Selection.activeObject) }, Formatting.Indented));
        return "Saved editor state.";
    }
    public static async Task<string> Run()
    {
        if (!EditorApplication.isPlaying) throw new Exception("Start Play Mode first.");
        checks.Clear(); int startFrame = Time.frameCount;
        try
        {
            await Load("Opening");
            var intro = Object.FindAnyObjectByType<IntroStage>();
            intro.keyboardControl = false; intro.Replay();
            var opening = intro.DialoguePlayer;
            await Until(() => { if (opening.StepIndex < 6) opening.Advance(); return opening.StepIndex == 6; });
            opening.Advance();
            Check(opening.View.Body.text == "咦？奇怪⋯⋯" && intro.blinkFrame.Amount == 0, "Last intro line is completely readable before the first blink.");
            Check(opening.View.Body.alignment == TMPro.TextAlignmentOptions.MidlineLeft, "Intro text uses the shared glyph-centered dialogue view.");
            Preview("intro-final-line.png");
            opening.Advance(); await Until(() => intro.blinkFrame.Amount > 0.4f);
            Check(intro.CurrentPhase == IntroStage.Phase.Intro, "Blink starts after the final line.");
            await Until(() => intro.blinkFrame.Amount > 0.99f);
            await Until(() => intro.CurrentPhase == IntroStage.Phase.Title);
            Check(intro.CurrentPhase == IntroStage.Phase.Title && intro.title.gameObject.activeSelf && intro.prompt.gameObject.activeSelf, "Intro still hands off to the lit title and prompt.");

            await Load("Day1");
            var story1 = Object.FindAnyObjectByType<Day1Narrative>();
            await Until(() => story1.CurrentEntry == "day1.arrival");
            await Wait(0.6f); story1.Player.Advance();
            Canvas.ForceUpdateCanvases();
            var panel = (RectTransform)story1.Player.View.transform;
            Check(Mathf.Abs(panel.rect.height - 202) < 0.1f && story1.Player.View.Body.alignment == TMPro.TextAlignmentOptions.MidlineLeft, "Day1 uses the intro's 202px frame and vertically centered dialogue.");
            Preview("day1-dialogue.png");
            await Drain(story1);
            var motor = story1.Actor;
            Check(!story1.GetComponentInChildren<NarrativeCaption>(true).IsShowing && !motor.HasMotionControl, "Day1 arrival returns controls without the extra Space caption.");
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            Check(all.Where(t => t.name == "Objective Card" || t.name == "Controls").All(t => !t.gameObject.activeSelf), "Day1 extra objective/instructions are hidden.");
            Check(!Object.FindAnyObjectByType<CharacterStateHud>().transform.Find("State Card").gameObject.activeSelf, "The extra character/skill instructions are hidden during normal play.");
            var character = motor.GetComponent<CharacterAbilityController>();
            var audio = motor.GetComponent<CharacterAudioFx>();
            var animator = motor.GetComponentInChildren<Animator>();
            Place(motor, new Vector2(1.5f, 2.1f)); await Until(() => motor.IsGrounded);
            Jump(motor); await Wait(0.25f);
            int audioBefore = audio.PlayedSoundCount, fartCount = 0;
            Action<AbilityFxEvent> onFx = fx => { if (fx.Cue == AbilityFxCues.Fart) fartCount++; };
            character.FxRequested += onFx;
            Jump(motor); await Wait(0.06f);
            Check(motor.Velocity.y > 5 && fartCount == 1 && animator.GetInteger("Action") == 2, "Real second jump propels upward and plays the fart animation once.");
            Check(audio.PlayedSoundCount == audioBefore + 1 && audio.LastCue == AbilityFxCues.Fart, "Second jump plays one fart sound without a duplicate jump sound.");
            Preview("double-jump-fart.png");
            Jump(motor); await Wait(0.06f);
            Check(fartCount == 1, "A third airborne press cannot repeat the fart jump.");
            character.FxRequested -= onFx;
            motor.GetComponent<LevelProgressController>().Respawn(); await Wait(0.2f);

            var vent = Object.FindObjectsByType<StageBreakaway>().Single(x => x.name == "Breakaway Vent");
            Place(motor, new Vector2(43.1f, 5.08f)); await Wait(0.9f);
            Check(vent.GetComponent<Collider2D>().enabled, "Vent remains solid through 0.9 seconds of visible warning.");
            Place(motor, new Vector2(45.1f, 5.13f)); await Wait(0.25f);
            story1.Player.Cancel(); await Wait(0.1f);
            Check(vent.GetComponent<Collider2D>().enabled, "Leaving the vent cancels its warning.");
            Place(motor, new Vector2(43.1f, 5.08f)); await Wait(1.8f);
            Check(!vent.GetComponent<Collider2D>().enabled, "Vent still collapses after the longer continuous warning.");
            var progress = motor.GetComponent<LevelProgressController>();
            progress.Respawn(); await Wait(0.15f);
            Place(motor, new Vector2(10, -1.2f)); await Wait(0.12f);
            var reaction = motor.GetComponent<CharacterHazardResponse>();
            Check(reaction.IsReacting && reaction.CurrentState == CharacterHazardKind.Fall && !motor.GetComponent<Rigidbody2D>().simulated, "Falling pauses before checkpoint respawn.");
            Check(Read<UnityEngine.UI.Text>(Object.FindAnyObjectByType<CharacterStateHud>(), "label").text.Contains("失足墜落"), "Fall pause briefly explains the death.");
            Preview("fall-feedback.png");
            await Wait(0.3f); Check(reaction.IsReacting, "Fall is not erased by an immediate restart.");
            await Until(() => !reaction.IsReacting);
            Check(motor.Position.y > 0 && motor.enabled && motor.GetComponent<Rigidbody2D>().simulated, "Fall pause completes and restores movement and physics at checkpoint.");

            await Load("Day2");
            var story2 = Object.FindAnyObjectByType<Day2Narrative>();
            await Until(() => story2.CurrentEntry == "day2.arrival"); await Drain(story2);
            motor = story2.Actor; character = motor.GetComponent<CharacterAbilityController>();
            panel = (RectTransform)story2.Player.View.transform;
            Check(Mathf.Abs(panel.rect.height - 202) < 0.1f, "Day2 uses the same compact dialogue frame.");
            var bottle = Read<Day3Bottle>(story2, "firstBottle");
            Place(motor, (Vector2)bottle.transform.position + Vector2.up * 0.9f);
            await Until(() => story2.CurrentEntry == "day2.first-bottle"); await Drain(story2);
            Check(story2.GetComponentInChildren<NarrativeCaption>(true).CurrentText == "J　施放技能", "J tutorial says only cast skill.");
            Place(motor, new Vector2(5, 2.1f)); await Wait(0.2f);
            Check(!story2.HasCompleted("day2.world-change") && story2.CurrentEntry == null, "Offscreen road changes do not trigger the road dialogue.");

            story2.enabled = false;
            await Grade(character, 0);
            var followers = Object.FindObjectsByType<Day2RoadFollower>();
            Check(followers.Length == 2, "Both street NPCs follow actual road surfaces.");
            foreach (var follower in followers) follower.GetComponent<Animator>().speed = 0;
            await Wait(0.1f);
            var high = followers.Select(f => f.transform.position.y).ToArray();
            await Grade(character, 1); await Wait(0.15f);
            for (int i = 0; i < followers.Length; i++) Check(Mathf.Abs(high[i] - followers[i].transform.position.y - 0.625f) < 0.04f, followers[i].name + " moves down to the lower road.");
            await Grade(character, 0); await Wait(0.15f);
            for (int i = 0; i < followers.Length; i++) Check(Mathf.Abs(high[i] - followers[i].transform.position.y) < 0.04f, followers[i].name + " returns to the higher road.");

            // Observe a real state change inside the third room, then allow time to see it.
            Place(motor, new Vector2(42.0f, 2.0f)); Camera.main.GetComponent<RoomCameraController>().RequestCut();
            await Until(() => motor.IsGrounded); await Wait(0.2f);
            story2.enabled = true; await Wait(0.1f);
            Check(character.TrySetGrade(1), "Schedule a road change in view.");
            await Until(() => character.WorldGrade == 1 && !character.IsWorldPending);
            Check(story2.CurrentEntry == null, "Visible road changes before the dialogue starts.");
            await Wait(0.3f); Check(story2.CurrentEntry == null, "Road remains visible for an observation interval.");
            await Until(() => story2.CurrentEntry == "day2.world-change");
            story2.Player.Advance(); Preview("day2-world-transition.png");
            await Drain(story2); story2.enabled = false;

            // World-state electricity powers immediately and catches an actor already inside.
            var wire = Object.FindObjectsByType<Day2ElectricHazard>(FindObjectsInactive.Include).Single(h => h.name == "Raised Short Wire");
            var hitbox = wire.GetComponent<BoxCollider2D>();
            Vector2 wireCenter = wire.transform.TransformPoint(hitbox.offset);
            Place(motor, new Vector2(wireCenter.x, 2.02f));
            await Until(() => motor.IsGrounded);
            Check(character.TrySetGrade(0), "Schedule road restoration above the lower wire.");
            await Until(() => character.WorldGrade == 0);
            await Until(() => motor.GetComponent<CharacterHazardResponse>().IsReacting, 0.5f);
            Check(wire.IsPowered && motor.GetComponent<CharacterHazardResponse>().CurrentState == CharacterHazardKind.Electricity, "Restoring the low road electrocutes an actor on its wire without an extra off cycle.");
            await Until(() => !motor.GetComponent<CharacterHazardResponse>().IsReacting);
            Check(motor.enabled && motor.GetComponent<Rigidbody2D>().simulated && character.Grade == 0, "Electrical death restores normal checkpoint state.");
            File.WriteAllText(Root + "play-verification.json", JsonConvert.SerializeObject(new { passed = true, startFrame, endFrame = Time.frameCount, checks,
                limitations = "Controlled placement and input events in real scenes; continuous full playthrough and desktop keyboard focus are not covered." }, Formatting.Indented));
            return JsonConvert.SerializeObject(new { passed = true, count = checks.Count });
        }
        catch (Exception e)
        {
            File.WriteAllText(Root + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, startFrame, endFrame = Time.frameCount, checks, error = e.ToString() }, Formatting.Indented));
            throw;
        }
    }
    public static string Restore()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play first.");
        var data = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Root + "editor-before.json"));
        EditorSceneManager.RestoreSceneManagerSetup(data["scenes"].ToObject<SceneSetup[]>());
        Application.runInBackground = (bool)data["runInBackground"];
        Selection.activeObject = AssetDatabase.LoadMainAssetAtPath((string)data["selection"]);
        return "Restored original editor state.";
    }
    public static string Preview(string name)
    {
        var camera = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
        var canvases = Object.FindObjectsByType<Canvas>().Where(c => c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var cameras = canvases.Select(c => c.worldCamera).ToArray(); var distances = canvases.Select(c => c.planeDistance).ToArray();
        var target = new RenderTexture(1920, 1080, 24); var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active; float aspect = camera.aspect;
        try
        {
            camera.targetTexture = target; camera.aspect = 16f / 9f;
            foreach (var canvas in canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1; }
            Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); pixels.Apply();
            File.WriteAllBytes(Root + name, pixels.EncodeToPNG()); return Root + name;
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++) { canvases[i].renderMode = RenderMode.ScreenSpaceOverlay; canvases[i].worldCamera = cameras[i]; canvases[i].planeDistance = distances[i]; }
            camera.targetTexture = oldTarget; camera.aspect = aspect; RenderTexture.active = oldActive;
            target.Release(); Object.Destroy(pixels); Object.Destroy(target);
        }
    }
}
