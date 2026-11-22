using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;

public static class TryTunnel
{
    private static CharacterAbilityController actor;
    private static PlatformerInput input;
    private static LevelProgressController progress;
    private static Day1Narrative story;
    private static StageSecretTunnel tunnel;
    private static TunnelCardPlayers pair;
    private static NarrativePlayer[] dialogues;
    private static readonly List<string> checks = new List<string>();
    private static readonly List<string> errors = new List<string>();
    private static bool capturedEscape;
    private static void Log(string text, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(text);
    }
    private static void Require(bool value, string message)
    {
        if (!value) throw new Exception(message + "; player=" + actor.Body.position);
        checks.Add(message);
    }
    private static void AdvanceDialogue()
    {
        foreach (var dialogue in dialogues)
            if (dialogue.IsPlaying && dialogue.StepIndex >= 0 && dialogue.Sequence.GetStep(dialogue.StepIndex).kind == NarrativeSequence.StepKind.Dialogue)
                dialogue.Advance();
    }
    private static void Capture(string name)
    {
        var camera = Camera.main;
        var position = camera.transform.position;
        var active = RenderTexture.active;
        var original = camera.targetTexture;
        var target = new RenderTexture(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.transform.position = new Vector3(50f, 5.625f, -10f);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes("verification/d1-tunnel-playthrough/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = original;
            camera.transform.position = position;
            RenderTexture.active = active;
            UnityEngine.Object.Destroy(image);
            UnityEngine.Object.Destroy(target);
        }
    }
    private static async Task WalkTo(float x)
    {
        float until = Time.time + 20f;
        DateTime watchdog = DateTime.UtcNow.AddSeconds(25);
        while (Mathf.Abs(actor.Body.position.x - x) > 0.12f && Time.time < until)
        {
            if (DateTime.UtcNow > watchdog) throw new Exception("Player loop stalled.");
            if (progress.IsReacting) throw new Exception("Unexpected hazard during tunnel traversal at " + actor.Body.position);
            AdvanceDialogue();
            input.Feed(Mathf.Clamp((x - actor.Body.position.x) * 6f, -1f, 1f), false);
            if (pair.HasTriggered && !capturedEscape)
            {
                capturedEscape = true;
                Capture("card-player-escape");
            }
            await Task.Delay(15);
        }
        input.Feed(0f, false);
        if (Mathf.Abs(actor.Body.position.x - x) > 0.3f) throw new Exception("Could not reach x=" + x + "; current=" + actor.Body.position + "; narrative=" + story.CurrentEntry);
    }
    private static async Task Wait(float seconds)
    {
        float end = Time.time + seconds;
        DateTime watchdog = DateTime.UtcNow.AddSeconds(10);
        while (Time.time < end)
        {
            if (DateTime.UtcNow > watchdog) throw new Exception("Player loop stalled.");
            AdvanceDialogue();
            await Task.Delay(15);
        }
    }
    public static async Task<string> Run()
    {
        if (!Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Day1") throw new Exception("Run in the existing D1 Play session.");
        Directory.CreateDirectory("verification/d1-tunnel-playthrough");
        actor = UnityEngine.Object.FindAnyObjectByType<CharacterAbilityController>();
        input = actor.GetComponent<PlatformerInput>();
        progress = actor.GetComponent<LevelProgressController>();
        story = UnityEngine.Object.FindAnyObjectByType<Day1Narrative>();
        tunnel = UnityEngine.Object.FindAnyObjectByType<StageSecretTunnel>();
        pair = UnityEngine.Object.FindAnyObjectByType<TunnelCardPlayers>();
        dialogues = UnityEngine.Object.FindObjectsByType<NarrativePlayer>();
        var cover = (GameObject)new SerializedObject(tunnel).FindProperty("closedTunnelCover").objectReferenceValue;
        var visual = (SpriteRenderer)new SerializedObject(pair).FindProperty("visual").objectReferenceValue;
        Vector2 initial = actor.Body.position;
        bool overrideBefore = input.IsOverridden;
        checks.Clear(); errors.Clear(); capturedEscape = false;
        Exception failure = null;
        Application.logMessageReceived += Log;
        try
        {
            Require(!progress.IsDebugFlightActive && !progress.IsReacting && !progress.IsCompleted, "The active D1 player uses normal physics without debug flight.");
            Require(initial.x > 43f && initial.x < 50f && tunnel.IsRevealed, "The existing session starts at the revealed left tunnel entrance.");
            Require(story.enabled && dialogues.All(d => d.enabled), "Narrative components remain enabled throughout the test.");
            input.SetOverride(true);
            await WalkTo(49.5f);
            Require(tunnel.IsRevealed && !cover.activeInHierarchy && !pair.HasTriggered && visual.enabled, "Walking inside keeps the passage and card players visible before their encounter.");
            await WalkTo(54f);
            await Wait(0.8f);
            Require(pair.HasTriggered && pair.HasEscaped && !visual.enabled, "Approaching the card players triggers and completes their escape animation.");
            Require(story.HasCompleted("day1.cards"), "The live card-player dialogue completes without suppressing narrative.");
            await WalkTo(61.5f);
            await Wait(0.1f);
            Require(!tunnel.IsRevealed && cover.activeInHierarchy && cover.GetComponent<SpriteRenderer>().enabled,
                "Walking out through the right entrance conceals the passage again.");
            Capture("concealed-after-exit");
            progress.Respawn();
            await Wait(0.2f);
            Require(actor.Body.position.x > 40f && actor.Body.position.x < 42f && !tunnel.IsRevealed && !pair.HasTriggered && !pair.HasEscaped,
                "Checkpoint respawn restores the concealed wall and resets the card-player encounter.");
            await WalkTo(44.5f);
            Require(tunnel.IsRevealed && !cover.activeInHierarchy && visual.enabled && actor.Grade == 0,
                "Normal walking from the service checkpoint touches the wall and reopens the tunnel while sober.");
            Capture("ready-at-entrance");
            Require(errors.Count == 0, "No new runtime errors occurred during the play-through.");
        }
        catch (Exception error) { failure = error; }
        finally
        {
            input.Feed(0f, false);
            input.SetOverride(overrideBefore);
            Application.logMessageReceived -= Log;
        }
        string json = JsonConvert.SerializeObject(new { passed = failure == null, initialPosition = initial.ToString(), finalPosition = actor.Body.position.ToString(),
            checks, errors, failure = failure?.ToString(), playModeLeftRunning = true,
            scope = "Used the user's existing D1 Play session. Continuous normal walking through the tunnel, real dialogue advancement, card-player escape, right exit, checkpoint respawn, and walking back through the left entrance. No initial or traversal teleports, abilities, flight, scene reload, or saved scene edits." }, Formatting.Indented);
        File.WriteAllText("verification/d1-tunnel-playthrough/verification.json", json);
        return json;
    }
}
