using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OverMyDeadBody;
using OverMyDeadBody.Editor;
using UniRx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyTunnelTriggers
{
    private const string Root = "verification/tunnel-dialogue-separated/";
    private static readonly List<string> checks = new();
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks.Add(message); }
    private static void Write(string path, object value) => File.WriteAllText(Root + path, JsonConvert.SerializeObject(value, Formatting.Indented));
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        double timeout = EditorApplication.timeSinceStartup + seconds + 8;
        while (Time.time < until)
        {
            if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Player loop stopped.");
            await Task.Delay(10);
        }
    }
    private static async Task Until(Func<bool> condition)
    {
        double timeout = EditorApplication.timeSinceStartup + 6;
        while (!condition()) { if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Gameplay condition timed out."); await Task.Delay(10); }
    }
    private static void Place(PlatformerMotor actor, float x, float y)
    { actor.Relocate(new Vector2(x, y)); Physics2D.SyncTransforms(); }
    private static void Move(PlatformerInput input, float direction) => typeof(PlatformerInput).GetProperty("Direction").SetValue(input, new Vector2(direction, 0));
    private static async Task Finish(NarrativePlayer player)
    {
        double timeout = EditorApplication.timeSinceStartup + 6;
        while (player.IsPlaying)
        {
            player.Advance(); await Wait(0.03f);
            if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Dialogue did not finish.");
        }
    }
    public static string Prepare()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        if (EditorApplication.isPlaying || setup.Any(s => SceneManager.GetSceneByPath(s.path).isDirty)) throw new Exception("Requires clean Edit Mode.");
        Write("editor-before.json", new { scenes = setup.Select(s => new { s.path, s.isLoaded, s.isActive }),
            selection = Selection.activeObject == null ? "" : GlobalObjectId.GetGlobalObjectIdSlow(Selection.activeObject).ToString(), Application.runInBackground });
        StagePlayMode.Play(GameStage.Day1);
        return "Day1 trigger verification started.";
    }
    public static async Task<string> Run()
    {
        checks.Clear();
        int firstFrame = Time.frameCount;
        var story = Object.FindAnyObjectByType<Day1Narrative>();
        var actor = story.Actor;
        var input = actor.GetComponent<PlatformerInput>();
        var reveal = Object.FindAnyObjectByType<StageSecretTunnel>();
        var mechanism = reveal.GetComponent<BoxCollider2D>();
        var trigger = Object.FindAnyObjectByType<LevelNarrativeTrigger>();
        var area = trigger.GetComponent<BoxCollider2D>();
        Vector3 areaPosition = area.transform.position;
        try
        {
            await Until(() => story.Player.IsPlaying);
            story.Player.Cancel();
            Place(actor, 41, 5.74f); await Wait(0.12f);
            Check(mechanism != area && mechanism.isTrigger && area.isTrigger, "Mechanism and dialogue use distinct nonblocking colliders.");
            Check(trigger.Story == story && trigger.EntryId == "day1.tunnel", "The interior trigger requests the scene's managed tunnel entry.");
            Bounds mechanismBounds = mechanism.bounds;
            area.transform.position += Vector3.right;
            Physics2D.SyncTransforms();
            Check(mechanism.bounds == mechanismBounds, "Moving the dialogue area does not move the mechanism area.");
            area.transform.position = areaPosition; Physics2D.SyncTransforms();

            trigger.enabled = false;
            Place(actor, 43.42f, 5.125f); await Wait(0.12f);
            Move(input, 1);
            await Until(() => actor.Position.x > 45.2f);
            Move(input, 0);
            Check(reveal.IsRevealed && !story.Player.IsPlaying, "Disabling the dialogue component independently preserves reveal and passage.");
            Place(actor, 41, 5.74f); await Wait(0.12f);
            trigger.enabled = true;

            area.enabled = false;
            Place(actor, 43.42f, 5.125f); await Wait(0.12f);
            Check(reveal.IsRevealed && !story.Player.IsPlaying, "Disabling dialogue leaves entrance reveal functional.");
            Move(input, 1);
            await Until(() => actor.Position.x > 45.2f);
            Move(input, 0);
            Check(!story.Player.IsPlaying && input.enabled, "Real physics movement can enter the revealed tunnel with dialogue disabled.");
            Place(actor, 41, 5.74f); await Wait(0.12f);
            area.enabled = true;
            Place(actor, 43.42f, 5.125f); await Wait(0.12f);
            Check(reveal.IsRevealed && !story.Player.IsPlaying && input.enabled, "Entrance contact reveals the passage without locking controls or showing dialogue.");
            Place(actor, area.bounds.min.x + 0.1f, 5.125f); await Wait(0.12f);
            Check(!story.Player.IsPlaying, "Partial overlap does not count as full entry.");

            Place(actor, 43.42f, 5.125f); await Wait(0.1f);
            Move(input, 1);
            await Until(() => story.CurrentEntry == "day1.tunnel");
            Move(input, 0);
            var shape = actor.GetComponent<Collider2D>();
            Check(shape.bounds.min.x >= area.bounds.min.x && shape.bounds.max.x <= area.bounds.max.x,
                "Walking fully into the independent area starts the conversation.");
            Check(reveal.IsRevealed && !input.enabled, "The passage remains open throughout the interior conversation.");
            await Finish(story.Player);
            Check(story.HasCompleted("day1.tunnel") && input.enabled && !actor.HasMotionControl, "Completion restores controls and records the entry once.");
            Place(actor, 41, 5.74f); await Wait(0.12f);
            Check(!reveal.IsRevealed, "Leaving still restores the closed tunnel cover.");
            Place(actor, 45.1f, 5.125f); await Wait(0.15f);
            Check(reveal.IsRevealed && !story.Player.IsPlaying, "Re-entry reveals the tunnel without replaying completed dialogue.");

            ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default);
            await Until(() => story.CurrentEntry == "day1.arrival");
            story.Player.Cancel();
            Place(actor, 45.1f, 5.125f);
            await Until(() => story.CurrentEntry == "day1.tunnel");
            Check(!story.HasCompleted("day1.tunnel"), "Full restart rearms the independent dialogue trigger.");
            story.Player.Cancel(); await Wait(0.12f);
            Check(!story.Player.IsPlaying, "Cancellation does not reopen while the actor stays inside.");
            Place(actor, 41, 5.74f); await Wait(0.12f);
            Place(actor, 45.1f, 5.125f);
            await Until(() => story.CurrentEntry == "day1.tunnel");
            Check(story.Player.IsPlaying, "Leaving and returning retries cancelled dialogue.");
            Write("play-verification.json", new { passed = true, firstFrame, lastFrame = Time.frameCount, checks,
                limitations = "Real movement and collisions tested around the tunnel; not a continuous full-level playthrough or desktop keyboard-focus test." });
            return JsonConvert.SerializeObject(new { passed = true, count = checks.Count, checks });
        }
        catch (Exception error)
        {
            Write("play-verification.json", new { passed = false, firstFrame, lastFrame = Time.frameCount, checks, error = error.ToString() });
            throw;
        }
        finally
        {
            Move(input, 0); story.Player.Cancel();
            trigger.enabled = true; area.enabled = true; area.transform.position = areaPosition;
        }
    }
    public static string Restore()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode first.");
        var before = JObject.Parse(File.ReadAllText(Root + "editor-before.json"));
        EditorSceneManager.RestoreSceneManagerSetup(before["scenes"].Select(s => new SceneSetup { path = (string)s["path"], isLoaded = (bool)s["isLoaded"], isActive = (bool)s["isActive"] }).ToArray());
        Application.runInBackground = (bool)before["runInBackground"];
        if (GlobalObjectId.TryParse((string)before["selection"], out var selection)) Selection.activeObject = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(selection);
        return "Restored original scenes, selection and settings.";
    }
}
