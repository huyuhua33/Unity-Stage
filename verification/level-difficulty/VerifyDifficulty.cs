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

public static class VerifyDifficulty
{
    private static PlatformerMotor motor;
    private static PlatformerInput input;
    private static LevelProgressController progress;
    private static CharacterAbilityController actor;
    private static readonly List<string> checks = new List<string>();
    private static readonly List<string> errors = new List<string>();
    private static void Log(string message, string stack, LogType kind)
    {
        if (kind == LogType.Error || kind == LogType.Exception || kind == LogType.Assert) errors.Add(message);
    }
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(8);
    }
    private static void Require(bool value, string message)
    {
        if (!value) throw new Exception(message + "; position=" + motor.Position + "; reacting=" + progress.IsReacting);
    }
    private static void Setup()
    {
        if (!Application.isPlaying) throw new Exception("Run in Play Mode.");
        progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
        motor = progress.GetComponent<PlatformerMotor>();
        input = progress.GetComponent<PlatformerInput>();
        actor = progress.GetComponent<CharacterAbilityController>();
        foreach (var narrative in UnityEngine.Object.FindObjectsByType<LevelNarrative>(FindObjectsInactive.Include)) narrative.enabled = false;
        foreach (var player in UnityEngine.Object.FindObjectsByType<NarrativePlayer>(FindObjectsInactive.Include)) { player.Cancel(); player.enabled = false; }
        input.enabled = true;
        motor.enabled = true;
        input.SetOverride(true);
        checks.Clear(); errors.Clear();
        Application.logMessageReceived += Log;
        Require(!motor.AirJumpEnabled, "Use the actual no-double-jump loadout");
    }
    private static async Task Place(float x, float floor)
    {
        input.Feed(0f, false);
        actor.ResetRuntime();
        motor.Respawn(new Vector2(x, floor + 0.72f));
        await Wait(0.2f);
        Require(motor.IsGrounded, "Starting floor not supported");
    }
    private static async Task RunTo(float x, float limit = 1f)
    {
        float until = Time.time + limit;
        input.Feed(1f, false);
        while (motor.Position.x < x && Time.time < until && !progress.IsReacting) await Task.Delay(8);
        Require(!progress.IsReacting && motor.Position.x >= x - 0.07f, "Could not reach takeoff " + x);
    }
    private static async Task JumpTo(float x, float floor)
    {
        Require(motor.IsGrounded, "Jump requires a supported takeoff");
        input.Feed(1f, true);
        input.Press("Jump");
        float began = Time.time;
        bool airborne = false;
        float peak = motor.Position.y;
        while (Time.time - began < 1.4f)
        {
            input.Feed(Mathf.Clamp((x - motor.Position.x) * 6f, -1f, 1f), true);
            await Task.Delay(8);
            peak = Mathf.Max(peak, motor.Position.y);
            airborne |= !motor.IsGrounded;
            Require(!progress.IsReacting, "Jump hit a hazard");
            if (airborne && motor.IsGrounded && Time.time - began > 0.2f)
            {
                input.Feed(0f, false);
                Require(Mathf.Abs(motor.Position.x - x) < 0.8f && Mathf.Abs(motor.GetComponent<Collider2D>().bounds.min.y - floor) < 0.1f,
                    "Landed outside target " + x + "/" + floor + "; peak=" + peak);
                return;
            }
        }
        throw new Exception("Failed to land at " + x + "/" + floor + "; current=" + motor.Position);
    }
    private static BoxCollider2D Box(string name) => UnityEngine.Object.FindObjectsByType<BoxCollider2D>(FindObjectsInactive.Include).Single(c => c.name == name);
    private static async Task Cross(BoxCollider2D box, float floor, float approachFloor = float.NaN)
    {
        float min = box.bounds.min.x, max = box.bounds.max.x;
        await Place(min - 1.55f, float.IsNaN(approachFloor) ? floor : approachFloor);
        await RunTo(min - 0.85f);
        await JumpTo(max + 0.8f, floor);
        checks.Add("Normal held jump cleared " + box.name + " (width " + box.bounds.size.x.ToString("F2") + ") with the live hazard active.");
    }
    private static string Save(string day, Exception failure)
    {
        Application.logMessageReceived -= Log;
        input.Feed(0f, false);
        input.SetOverride(false);
        var report = new { passed = failure == null && errors.Count == 0, checks, errors, failure = failure?.ToString(),
            scene = day, airJumpEnabled = motor.AirJumpEnabled, usedAbilities = false,
            scope = "Independent crossings place the actor before each obstacle; carton ascent is continuous from the office to Service Landing. This is not a full-level completion test." };
        string json = JsonConvert.SerializeObject(report, Formatting.Indented);
        File.WriteAllText("verification/level-difficulty/" + day + "-verification.json", json);
        return json;
    }
    public static async Task<string> Day1()
    {
        Setup(); Exception failure = null;
        try
        {
            foreach (string name in new[] { "Glass 0200", "Glass 0440", "Glass 0720", "Glass 0960" }) await Cross(Box(name), 0.625f);
            await Place(20f, 0.625f);
            await RunTo(21f);
            await JumpTo(24.15f, 1.875f);
            checks.Add("Normal jump reaches the first carton from the office floor.");
            foreach (var target in new[] { new Vector2(26.75f, 3.125f), new Vector2(29.2f, 4.375f), new Vector2(32.05f, 5f), new Vector2(34.55f, 5f), new Vector2(37.25f, 5f) })
            {
                // Build forward speed on the current carton without waiting out its collapse timer.
                await RunTo(motor.Position.x + 0.18f, 0.3f);
                await JumpTo(target.x, target.y);
            }
            checks.Add("Continuous carton ascent reaches Service Landing with normal jumps, no abilities or air jump, while collapse is enabled.");
        }
        catch (Exception error) { failure = error; }
        return Save("Day1", failure);
    }
    public static async Task<string> Day2()
    {
        Setup(); Exception failure = null;
        try
        {
            foreach (string name in new[] { "Training Wire", "Raised Short Wire", "East Street Wire" })
            {
                var box = Box(name);
                var power = box.GetComponent<Day2ElectricHazard>();
                power.enabled = false;
                box.enabled = true; // Keep the real damage trigger on throughout the jump, independent of power-cycle luck.
                Physics2D.SyncTransforms();
                try
                {
                    float floor = name == "Training Wire" ? 3.125f : 0.625f;
                    await Cross(box, floor);
                }
                finally { power.enabled = true; power.ResetObstacle(); }
            }
        }
        catch (Exception error) { failure = error; }
        return Save("Day2", failure);
    }
}
