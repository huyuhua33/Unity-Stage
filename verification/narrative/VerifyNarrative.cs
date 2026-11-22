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
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyNarrative
{
    private const string Root = "verification/narrative/";
    private static readonly List<string> checks = new();
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks.Add(message);
    }
    private static void Write(string file, object value) =>
        File.WriteAllText(Root + file, JsonConvert.SerializeObject(value, Formatting.Indented));
    private static async Task Wait(float seconds)
    {
        double end = Time.realtimeSinceStartupAsDouble + seconds;
        double timeout = EditorApplication.timeSinceStartup + seconds + 8;
        int frame = Time.frameCount;
        do
        {
            if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Player loop stopped.");
            await Task.Delay(15);
        } while (Time.realtimeSinceStartupAsDouble < end || Time.frameCount <= frame);
    }

    public static string Prepare()
    {
        if (EditorApplication.isPlaying) throw new Exception("Requires Edit Mode.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        Check(setup.All(s => !SceneManager.GetSceneByPath(s.path).isDirty), "Open scenes have no unsaved changes.");
        Directory.CreateDirectory(Root);
        Write("editor-before.json", new
        {
            scenes = setup.Select(s => new { s.path, s.isLoaded, s.isActive }),
            selection = Selection.activeObject == null ? "" : AssetDatabase.GetAssetPath(Selection.activeObject),
            runInBackground = Application.runInBackground
        });
        EditorSceneManager.OpenScene(NarrativeInstaller.DemoPath, OpenSceneMode.Single);
        return "Demo ready; original scene setup recorded.";
    }

    public static string Audit()
    {
        checks.Clear();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NarrativeInstaller.PrefabPath);
        Check(prefab != null && prefab.GetComponent<NarrativePlayer>() != null, "Reusable narrative Prefab exists.");
        var body = prefab.GetComponentInChildren<DialogueView>(true).Body;
        Check(body.fontSize == 64 && body.color == Color.white && !body.enableAutoSizing,
            "Dialogue uses fixed 64 reference pixels and #FFFFFF.");
        Check(AssetDatabase.GetAssetPath(body.font.sourceFontFile) == NarrativeInstaller.FontSource &&
              body.fontStyle == FontStyles.Normal, "Font is the actual imported Naikai SemiBold face without synthetic bold.");
        foreach (string path in new[] { NarrativeInstaller.ArrivalPath, NarrativeInstaller.InspectPath })
        {
            var sequence = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(path);
            Check(sequence.Validate(out _), path + ": valid sequence.");
            Check(Enumerable.Range(0, sequence.Count).Where(i => sequence.GetStep(i).kind == NarrativeSequence.StepKind.Dialogue)
                .All(i => !string.IsNullOrWhiteSpace(sequence.GetStep(i).lineId)), path + ": stable dialogue IDs.");
        }
        Check(File.Exists(NarrativeInstaller.DemoPath), "Playable demo scene exists.");
        var intro = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/OMDB_InteractiveIntro.prefab").GetComponent<IntroStage>();
        var introBody = intro.DialoguePlayer.View.Body;
        Check(introBody.fontSize == 64 && introBody.color == Color.white &&
              AssetDatabase.GetAssetPath(introBody.font.sourceFontFile) == NarrativeInstaller.FontSource,
            "Existing opening Prefab uses the requested typography.");
        Write("audit.json", new { passed = true, checks });
        return JsonConvert.SerializeObject(new { passed = true, checks });
    }

    private static NarrativeSequence Make(params NarrativeSequence.Step[] steps)
    {
        var sequence = ScriptableObject.CreateInstance<NarrativeSequence>();
        typeof(NarrativeSequence).GetField("steps", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(sequence, steps);
        return sequence;
    }
    private static async Task FinishLines(NarrativePlayer player)
    {
        for (int i = 0; i < 30 && player.IsPlaying; i++)
        {
            player.Advance();
            await Wait(0.035f);
        }
        Check(!player.IsPlaying, "Every demo dialogue reaches completion.");
    }

    public static async Task<string> Run()
    {
        if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != NarrativeInstaller.DemoPath)
            throw new Exception("Run in DialogueDemo Play Mode.");
        checks.Clear();
        int startFrame = Time.frameCount;
        var player = Object.FindAnyObjectByType<NarrativePlayer>();
        var motor = Object.FindAnyObjectByType<PlatformerMotor>();
        var input = motor.GetComponent<PlatformerInput>();
        var triggers = Object.FindObjectsByType<NarrativeTrigger>();
        var arrival = triggers.Single(t => t.name == "Arrival Trigger");
        var inspection = triggers.Single(t => t.name.StartsWith("Inspect Trigger"));
        var director = player.GetComponent<PlayableDirector>();
        var source = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(NarrativeInstaller.ArrivalPath);
        string sourceBefore = EditorJsonUtility.ToJson(source);
        var transient = new List<NarrativeSequence>();
        Gamepad pad = null;
        GameObject secondCollider = null;
        float originalScale = Time.timeScale;
        try
        {
            await Wait(0.15f);
            Check(player.IsPlaying && ReferenceEquals(player.Owner, arrival), "Real 2D trigger contact starts the arrival sequence.");
            Check(motor.HasMotionControl && !input.enabled, "Dialogue owns motion and suspends gameplay input.");
            Check(!player.TryPlay(source, motor), "A second sequence cannot overlap the current sequence.");
            player.View.Show("主角", source.GetStep(0).text);
            await Wait(0.07f);
            Check(!player.View.IsRevealed, "Dialogue reveals characters over successive game frames.");
            player.Advance();
            Check(player.View.IsRevealed && player.StepIndex == 0, "First advance reveals the current page without skipping it.");
            player.Advance();
            await Wait(0.07f);
            Check(player.WaitingCue == "street.light" && director.state == PlayState.Playing,
                "Dialogue starts the bound Timeline and waits for completion.");
            player.Advance();
            Check(player.StepIndex == 1, "Continue cannot skip a waiting animation cue.");
            await Wait(1f);
            Check(player.StepIndex == 2 && player.WaitingCue == null, "Timeline completion resumes the next dialogue.");
            await FinishLines(player);
            Check(arrival.HasCompleted && !motor.HasMotionControl && input.enabled,
                "Completion consumes a once trigger and restores actor controls.");
            Check(!arrival.TryStart(motor), "A completed once trigger refuses replay.");

            motor.Relocate(new Vector2(3, -2.15f));
            Physics2D.SyncTransforms();
            await Wait(0.15f);
            Check(inspection.CanInteract && !player.IsPlaying, "Interact trigger requires contact and an explicit interaction.");
            secondCollider = new GameObject("Verification Second Collider");
            secondCollider.transform.SetParent(motor.transform, false);
            var extraCollider = secondCollider.AddComponent<BoxCollider2D>();
            extraCollider.size = new Vector2(0.3f, 0.3f);
            var primary = motor.GetComponent<Collider2D>();
            Physics2D.SyncTransforms();
            await Wait(0.07f);
            primary.enabled = false;
            await Wait(0.07f);
            Check(inspection.CanInteract, "One exiting actor collider does not hide interaction while another remains.");
            primary.enabled = true;
            Object.Destroy(secondCollider);
            secondCollider = null;
            await Wait(0.07f);
            inspection.Interact();
            await Wait(0.07f);
            Check(player.IsPlaying && ReferenceEquals(player.Owner, inspection), "Interaction starts its own sequence.");
            await FinishLines(player);
            Check(inspection.CanInteract, "Repeatable interaction remains available after completion.");

            arrival.ResetTrigger();
            object blocker = new();
            Check(motor.TryAcquireMotion(blocker), "Another system can own motion.");
            Check(!arrival.TryStart(motor) && !arrival.HasCompleted, "Busy motion is respected without consuming the trigger.");
            motor.ReleaseMotion(blocker);
            Check(arrival.TryStart(motor), "Unconsumed trigger can start once motion becomes available.");
            await Wait(0.04f);
            player.Cancel();
            Check(!arrival.HasCompleted && !motor.HasMotionControl && input.enabled, "Cancellation releases control and permits a once-trigger retry.");
            arrival.TryStart(motor);
            arrival.enabled = false;
            Check(!player.IsPlaying && input.enabled && !arrival.HasCompleted, "Disabling the owning trigger cancels without consuming it.");
            arrival.enabled = true;
            input.enabled = false;
            player.TryPlay(source, motor);
            player.Cancel();
            Check(!input.enabled, "An originally disabled input stays disabled after dialogue.");
            input.enabled = true;

            Check(arrival.TryStart(motor), "Cancelled sequence can restart.");
            await Wait(0.04f);
            motor.Respawn(motor.Position);
            Check(!player.IsPlaying && !motor.HasMotionControl && input.enabled, "Respawn cancels dialogue and releases its temporary state.");
            Check(arrival.TryStart(motor), "Sequence can restart after respawn.");
            await Wait(0.04f);
            motor.enabled = false;
            Check(!player.IsPlaying && input.enabled, "Actor disable cancels dialogue and restores input.");
            motor.enabled = true;

            var paged = Make(new NarrativeSequence.Step { kind = NarrativeSequence.StepKind.Dialogue, lineId = "test.long",
                text = string.Concat(Enumerable.Repeat("沿著這條路，快點回家吧。", 16)) });
            transient.Add(paged);
            Check(player.TryPlay(paged, motor), "Long dialogue can start.");
            await Wait(0.08f);
            int pages = player.View.Body.textInfo.pageCount;
            Check(pages > 1 && player.View.Body.fontSize == 64, "Long text paginates while preserving 64px typography.");
            for (int page = 1; page <= pages; page++)
            {
                player.Advance();
                Check(player.View.IsRevealed && player.View.Body.pageToDisplay == page, "Page " + page + " reveals in place.");
                player.Advance();
                if (page < pages) Check(player.IsPlaying && player.StepIndex == 0, "Pagination stays on the same sequence step.");
            }
            await Wait(0.05f);
            Check(!player.IsPlaying, "Final page completes the long line.");

            var cue = Make(new NarrativeSequence.Step { kind = NarrativeSequence.StepKind.Cue, cue = "test.external", waitForCompletion = true },
                new NarrativeSequence.Step { kind = NarrativeSequence.StepKind.Dialogue, text = "回家吧。", lineId = "test.after-cue" });
            transient.Add(cue);
            player.TryPlay(cue, motor);
            await Wait(0.05f);
            player.CompleteCue("wrong");
            await Wait(0.04f);
            Check(player.StepIndex == 0, "Unrelated completion cannot release another cue.");
            player.CompleteCue("test.external");
            await Wait(0.05f);
            Check(player.StepIndex == 1, "External animation-event completion advances the matching cue.");
            player.Cancel();

            var delay = Make(new NarrativeSequence.Step { kind = NarrativeSequence.StepKind.Delay, seconds = 0.06f },
                new NarrativeSequence.Step { kind = NarrativeSequence.StepKind.Dialogue, lineId = "test.unscaled", text = "快點回家吧。" });
            transient.Add(delay);
            Time.timeScale = 0;
            player.TryPlay(delay, motor);
            await Wait(0.3f);
            Check(player.StepIndex == 1 && player.View.Body.maxVisibleCharacters > 0,
                "Delays and typewriter continue using unscaled time.");
            player.Cancel();
            Time.timeScale = originalScale;

            player.TryPlay(source, motor);
            await Wait(0.05f);
            player.Advance(); player.Advance();
            await Wait(0.06f);
            Check(director.state == PlayState.Playing, "Timeline is running before interruption.");
            player.enabled = false;
            Check(!player.IsPlaying && director.state != PlayState.Playing && !motor.HasMotionControl && input.enabled,
                "Disabling the player stops its Timeline and releases actor controls.");
            player.enabled = true;

            player.TryPlay(source, motor);
            await Wait(0.05f);
            pad = InputSystem.AddDevice<Gamepad>();
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            await Wait(0.08f);
            Check(player.View.IsRevealed && player.StepIndex == 0, "Bound gamepad South input reveals the dialogue.");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            await Wait(0.03f);
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            await Wait(0.08f);
            Check(!player.IsPlaying && input.enabled, "Bound gamepad East input cancels and restores gameplay.");
            Check(EditorJsonUtility.ToJson(source) == sourceBefore, "Playback never mutates the shared sequence asset.");
            Check(Time.frameCount > startFrame, "Verification spans real Play Mode frames.");
            Write("play-verification.json", new { passed = true, startFrame, endFrame = Time.frameCount, checks,
                limitations = "Synthetic gamepad bindings verified; physical keyboard/mouse focus and full level playthrough are not covered." });
            return JsonConvert.SerializeObject(new { passed = true, count = checks.Count, checks });
        }
        catch (Exception error)
        {
            Write("play-verification.json", new { passed = false, startFrame, endFrame = Time.frameCount, checks, error = error.ToString() });
            throw;
        }
        finally
        {
            Time.timeScale = originalScale;
            player.Cancel();
            if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
            if (secondCollider != null) Object.Destroy(secondCollider);
            foreach (var sequence in transient) Object.Destroy(sequence);
        }
    }

    public static string Preview()
    {
        if (!EditorApplication.isPlaying) throw new Exception("Render preview in Play Mode.");
        var player = Object.FindAnyObjectByType<NarrativePlayer>();
        var camera = Object.FindAnyObjectByType<Camera>();
        var canvas = player.GetComponentInChildren<Canvas>();
        var originalMode = canvas.renderMode;
        var originalCamera = canvas.worldCamera;
        float originalPlane = canvas.planeDistance;
        var originalTarget = camera.targetTexture;
        var originalActive = RenderTexture.active;
        float originalAspect = camera.aspect;
        var target = new RenderTexture(1920, 1080, 24);
        var texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.aspect = 1920f / 1080f;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Root + "dialogue-preview.png", texture.EncodeToPNG());
            return Root + "dialogue-preview.png";
        }
        finally
        {
            canvas.renderMode = originalMode;
            canvas.worldCamera = originalCamera;
            canvas.planeDistance = originalPlane;
            camera.targetTexture = originalTarget;
            camera.aspect = originalAspect;
            RenderTexture.active = originalActive;
            target.Release();
            Object.Destroy(texture);
            Object.Destroy(target);
        }
    }

    public static string Restore()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode before restoring.");
        var snapshot = JObject.Parse(File.ReadAllText(Root + "editor-before.json"));
        var setup = new List<SceneSetup>();
        foreach (var scene in snapshot["scenes"])
            setup.Add(new SceneSetup { path = (string)scene["path"], isLoaded = (bool)scene["isLoaded"], isActive = (bool)scene["isActive"] });
        EditorSceneManager.RestoreSceneManagerSetup(setup.ToArray());
        Application.runInBackground = (bool)snapshot["runInBackground"];
        string selection = (string)snapshot["selection"];
        if (!string.IsNullOrEmpty(selection)) Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(selection);
        return "Restored the original edit scenes, selection and background setting.";
    }
}
