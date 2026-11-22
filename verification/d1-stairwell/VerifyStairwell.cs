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

public static class VerifyStairwell
{
    private static PlatformerMotor motor;
    private static PlatformerInput input;
    private static LevelProgressController progress;
    private static readonly List<object> checks = new List<object>();
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        DateTime deadline = DateTime.UtcNow.AddSeconds(12);
        while (Time.time < until)
        {
            if (DateTime.UtcNow > deadline) throw new Exception("Player loop stopped ticking.");
            await Task.Delay(8);
        }
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message + "; position=" + motor.Position + "; velocity=" + motor.Velocity);
    }
    private static async Task JumpTo(float targetX, float minimumFloor, string name)
    {
        Require(motor.IsGrounded, "No ground for jump to " + name);
        input.Feed(Mathf.Clamp((targetX - motor.Position.x) * 6f, -1f, 1f), true);
        input.Press("Jump");
        Vector2 takeoff = motor.Position;
        float began = Time.time;
        float peak = motor.Position.y;
        bool airborne = false;
        while (Time.time - began < 2f)
        {
            // Counter the moving platform's inherited velocity while aiming for the landing.
            float desiredSpeed = Mathf.Clamp((targetX - motor.Position.x) * 8f, -5.78125f, 5.78125f);
            input.Feed(Mathf.Clamp((desiredSpeed - motor.Carry) / 5.78125f, -1f, 1f), true);
            await Wait(0.01f);
            peak = Mathf.Max(peak, motor.Position.y);
            airborne |= !motor.IsGrounded;
            Require(!progress.IsReacting, "Hazard contact on jump to " + name);
            if (airborne && motor.IsGrounded && Time.time - began > 0.15f)
            {
                float floor = motor.GetComponent<Collider2D>().bounds.min.y;
                Require(floor >= minimumFloor - 0.08f && Mathf.Abs(motor.Position.x - targetX) < 0.8f,
                    "Wrong landing for " + name + "; floor=" + floor + "; peak=" + peak);
                input.Feed(0f, false);
                checks.Add(new { name, takeoff = takeoff.ToString(), landing = motor.Position.ToString(), floor });
                return;
            }
        }
        throw new Exception("Could not land on " + name + "; position=" + motor.Position + "; peak=" + peak);
    }
    private static void Capture()
    {
        var camera = Camera.main;
        Vector3 position = camera.transform.position;
        var originalTarget = camera.targetTexture;
        var originalActive = RenderTexture.active;
        var target = new RenderTexture(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.transform.position = new Vector3(70f, 5.625f, -10f);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes("verification/d1-stairwell/after.png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = originalTarget;
            camera.transform.position = position;
            RenderTexture.active = originalActive;
            UnityEngine.Object.Destroy(image);
            UnityEngine.Object.Destroy(target);
        }
    }
    public static async Task<string> Run()
    {
        if (!Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Day1") throw new Exception("Run in Day1 Play Mode.");
        progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
        motor = progress.GetComponent<PlatformerMotor>();
        input = progress.GetComponent<PlatformerInput>();
        var actor = progress.GetComponent<CharacterAbilityController>();
        foreach (var story in UnityEngine.Object.FindObjectsByType<LevelNarrative>()) story.enabled = false;
        foreach (var player in UnityEngine.Object.FindObjectsByType<NarrativePlayer>()) { player.Cancel(); player.enabled = false; }
        // Keep the exit trigger/completion active, but suppress loading Day2 during this temporary check.
        var events = new SerializedObject(progress);
        events.FindProperty("onCompleted.m_PersistentCalls.m_Calls").ClearArray();
        events.ApplyModifiedPropertiesWithoutUndo();
        input.enabled = true;
        motor.enabled = true;
        input.SetOverride(true);
        checks.Clear();
        Exception failure = null;
        try
        {
            Require(!motor.AirJumpEnabled, "Use the real no-double-jump loadout");
            actor.ResetRuntime();
            motor.Respawn(new Vector2(63f, 1.345f));
            await Wait(0.2f);
            await JumpTo(64.95f, 1.4f, "Lower stairs");
            await JumpTo(65.95f, 2.45f, "Top of lower stairs");
            var platform = UnityEngine.Object.FindObjectsByType<PlatformSurface2D>().Single(p => p.name == "Moving Platform");
            float until = Time.time + 7f;
            while (!(platform.transform.position.x < 66.15f && platform.Velocity.x <= 0.01f) && Time.time < until) await Wait(0.01f);
            Require(Time.time < until, "Platform did not return to the boarding point");
            await JumpTo(65.8f, 3.7f, "Moving platform");
            until = Time.time + 7f;
            input.Feed(0f, false);
            while (motor.Position.x < 67.4f && Time.time < until)
            {
                Require(motor.IsGrounded && !progress.IsReacting, "Lost support while riding platform");
                await Wait(0.01f);
            }
            Require(Time.time < until, "Moving platform did not carry the player forward");
            await JumpTo(68.55f, 4.7f, "Middle stairs");
            await JumpTo(70.85f, 6.6f, "Upper stairs");
            await JumpTo(71.95f, 7.35f, "Top of upper stairs");
            await JumpTo(72.95f, 8.05f, "Elevator approach step");
            await JumpTo(74.4f, 8.7f, "Elevator floor");
            input.Feed(1f, false);
            until = Time.time + 2f;
            while (!progress.IsCompleted && Time.time < until)
            {
                Require(!progress.IsReacting, "Hazard before elevator exit");
                await Wait(0.01f);
            }
            Require(progress.IsCompleted, "The elevator exit did not complete D1");
            checks.Add(new { name = "Elevator exit", completed = true });
            Capture();
        }
        catch (Exception error) { failure = error; }
        finally { input.Feed(0f, false); input.SetOverride(false); }
        string json = JsonConvert.SerializeObject(new { passed = failure == null, checks, failure = failure?.ToString(),
            scope = "One initial placement at the stairwell checkpoint, then continuous walking, normal jumps and a moving-platform ride to the elevator. No abilities, air jumps, debug flight or further teleports. Dialogue and the Day2 scene load are suppressed only during verification." }, Formatting.Indented);
        File.WriteAllText("verification/d1-stairwell/play-verification.json", json);
        return json;
    }
}
