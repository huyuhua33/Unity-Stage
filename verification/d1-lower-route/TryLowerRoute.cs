using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEngine;

public static class TryLowerRoute
{
    private static CharacterAbilityController actor;
    private static PlatformerInput input;
    private static PlatformerMotor motor;
    private static LevelProgressController progress;
    private static readonly List<object> checks = new List<object>();
    private static readonly List<string> errors = new List<string>();
    private static string unexpectedRespawn;
    private static void Respawned() => unexpectedRespawn = "The player died and respawned from " + motor.Position;
    private static void Log(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message);
    }
    private static void Require(bool value, string message)
    {
        if (!value) throw new Exception(message + "; position=" + motor.Position + "; velocity=" + motor.Velocity + "; carry=" + motor.Carry);
    }
    private static void Steer(float x, bool jump = false)
    {
        float speed = Mathf.Clamp((x - motor.Position.x) * 8f, -5.78125f, 5.78125f);
        input.Feed(Mathf.Clamp((speed - motor.Carry) / 5.78125f, -1f, 1f), jump);
    }
    private static async Task Step()
    {
        foreach (var p in UnityEngine.Object.FindObjectsByType<NarrativePlayer>())
            if (p.IsPlaying && p.StepIndex >= 0 && p.Sequence.GetStep(p.StepIndex).kind == NarrativeSequence.StepKind.Dialogue) p.Advance();
        await Task.Delay(10);
        Require(unexpectedRespawn == null, unexpectedRespawn ?? "Unexpected respawn");
        Require(!progress.IsReacting, "Hazard contact during lower-route traversal");
    }
    private static async Task Until(Func<bool> condition, Action drive, float seconds, string message)
    {
        float end = Time.time + seconds;
        DateTime watchdog = DateTime.UtcNow.AddSeconds(seconds + 8f);
        while (!condition() && Time.time < end)
        {
            Require(DateTime.UtcNow < watchdog, "Player loop stopped");
            drive();
            await Step();
        }
        Require(condition(), message);
    }
    private static async Task Walk(float x, float seconds = 8f)
    {
        await Until(() => Mathf.Abs(motor.Position.x - x) < 0.07f, () => Steer(x), seconds, "Could not walk to " + x);
        Steer(x);
    }
    private static async Task Hold(float x, float seconds)
    {
        float end = Time.time + seconds;
        await Until(() => Time.time >= end, () => Steer(x), seconds + 1f, "Could not wait at " + x);
    }
    private static async Task JumpOntoWestConveyor()
    {
        Require(motor.IsGrounded, "A supported takeoff is required to board the conveyor");
        Vector2 takeoff = motor.Position;
        input.Feed(1f, true);
        input.Press("Jump");
        bool airborne = false;
        await Until(() => airborne && motor.IsGrounded && actor.Shape.bounds.min.y > 1f,
            () => { airborne |= !motor.IsGrounded; Steer(43.1f, true); }, 2f, "Could not jump onto the west conveyor");
        checks.Add(new { obstacle = "West conveyor raised edge", takeoff = takeoff.ToString(), landing = motor.Position.ToString(), result = "Boarded the conveyor with one normal jump." });
        Steer(43.1f);
    }
    private static async Task ClearLamp(string name, float bait, float retreat)
    {
        var lamp = UnityEngine.Object.FindObjectsByType<StageFallingLight>().Single(l => l.name == name);
        await Walk(bait);
        await Hold(bait, 0.1f);
        await Walk(retreat);
        await Hold(retreat, 2f);
        Require(!lamp.GetComponent<SpriteRenderer>().enabled && !lamp.GetComponent<Collider2D>().enabled, "Lamp did not finish falling: " + name);
        checks.Add(new { obstacle = name, result = "Triggered the warning, stepped back, and waited for the tube to fall and shatter." });
    }
    private static void Capture(string name)
    {
        var camera = Camera.main;
        var position = camera.transform.position;
        var oldActive = RenderTexture.active;
        var oldTarget = camera.targetTexture;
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
            File.WriteAllBytes("verification/d1-lower-route/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.transform.position = position;
            camera.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            UnityEngine.Object.Destroy(image);
            UnityEngine.Object.Destroy(target);
        }
    }
    public static async Task<string> Run()
    {
        if (!Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Day1") throw new Exception("Use the running D1 session.");
        Directory.CreateDirectory("verification/d1-lower-route");
        actor = UnityEngine.Object.FindAnyObjectByType<CharacterAbilityController>();
        motor = actor.Motor;
        input = actor.GetComponent<PlatformerInput>();
        progress = actor.GetComponent<LevelProgressController>();
        Vector2 initial = motor.Position;
        bool originalOverride = input.IsOverridden;
        checks.Clear(); errors.Clear(); unexpectedRespawn = null;
        Exception failure = null;
        Application.logMessageReceived += Log;
        motor.Respawned += Respawned;
        try
        {
            Require(!progress.IsDebugFlightActive && !progress.IsReacting && !motor.AirJumpEnabled, "Use normal physics and the actual no-air-jump loadout");
            input.SetOverride(true);
            if (motor.Position.y > 3.5f)
            {
                Require(motor.Position.x > 40f && motor.Position.x < 61.5f, "Start in the upper passage near the vent");
                await Walk(43.05f, 12f);
                await Until(() => motor.IsGrounded && actor.Shape.bounds.min.y < 1.5f, () => Steer(43.05f), 5f, "The breakaway vent did not drop to the lower route");
                checks.Add(new { obstacle = "Breakaway vent", result = "Stepped on the vent and fell naturally onto the lower conveyor route." });
            }
            Require(motor.Position.x < 44.5f && motor.Position.y < 3f, "Reach the lower west conveyor without teleporting");
            if (actor.Shape.bounds.min.y < 0.95f) await JumpOntoWestConveyor();
            Capture("lower-route-start");
            await ClearLamp("West Tube", 44.05f, 43.05f);
            await Walk(47.5f);
            await Until(() => motor.IsGrounded && Mathf.Abs(motor.Carry) < 0.01f && motor.Position.x > 47.8f,
                () => input.Feed(1f, false), 3f, "Could not step from the west conveyor onto the safe takeoff ground");
            var glass = UnityEngine.Object.FindObjectsByType<BoxCollider2D>().Single(b => b.name == "Glass 3120");
            Vector2 glassTakeoff = motor.Position;
            input.Feed(1f, true);
            input.Press("Jump");
            bool airborne = false;
            await Until(() => airborne && motor.IsGrounded && actor.Shape.bounds.min.x > glass.bounds.max.x + 0.05f,
                () => { airborne |= !motor.IsGrounded; input.Feed(1f, true); }, 2f, "Could not clear the glass strip");
            checks.Add(new { obstacle = "Glass 3120", takeoff = glassTakeoff.ToString(), landing = motor.Position.ToString(), result = "Cleared the active glass with one normal held jump." });
            await Walk(51.65f);
            await ClearLamp("East Tube", 52.12f, 51.65f);
            await Walk(55.9f);
            var chair = UnityEngine.Object.FindObjectsByType<PlatformSurface2D>().Single(p => p.name == "Rolling Swivel Chair");
            var chairBox = chair.GetComponent<BoxCollider2D>();
            await Until(() => chair.transform.position.x < 57.8f && chair.Velocity.x > 0.5f,
                () => Steer(55.9f), 5f, "The chair did not move away to open the landing");
            await Until(() => motor.IsGrounded && Mathf.Abs(motor.Carry) < 0.01f && motor.Position.x > 56.8f,
                () => input.Feed(1f, false), 3f, "Could not reach the ground before the chair");
            float chairTakeoffX = motor.Position.x;
            await Hold(chairTakeoffX, 0.08f);
            Vector2 chairTakeoff = motor.Position;
            float chairTakeoffFloor = actor.Shape.bounds.min.y;
            input.Feed(0f, true);
            input.Press("Jump");
            await Until(() => actor.Shape.bounds.min.y > chairTakeoffFloor + 0.65f,
                () => Steer(chairTakeoffX, true), 0.5f, "Could not rise above the chair");
            airborne = true;
            await Until(() => motor.IsGrounded && actor.Shape.bounds.min.x > chairBox.bounds.max.x + 0.05f,
                () => input.Feed(1f, true), 2f, "Could not land beyond the chair");
            checks.Add(new { obstacle = "Rolling Swivel Chair", takeoff = chairTakeoff.ToString(), landing = motor.Position.ToString(), result = "Waited for the chair to move away, then jumped from the ground over its active damage area." });
            await Walk(62.8f);
            await Hold(62.8f, 0.15f);
            Require(progress.Checkpoint != null && progress.Checkpoint.position.x > 62f, "The stairwell checkpoint did not activate");
            checks.Add(new { obstacle = "Stairwell checkpoint", result = "Reached the checkpoint continuously through the complete lower route." });
            Capture("lower-route-complete");
            Require(errors.Count == 0, "New runtime errors occurred");
        }
        catch (Exception error) { failure = error; Capture("lower-route-result"); }
        finally { input.Feed(0f, false); input.SetOverride(originalOverride); Application.logMessageReceived -= Log; motor.Respawned -= Respawned; }
        string json = JsonConvert.SerializeObject(new { passed = failure == null, initialPosition = initial.ToString(), finalPosition = motor.Position.ToString(), checks, errors, failure = failure?.ToString(),
            playModeLeftRunning = true, scope = "Existing D1 session, natural vent drop, both falling lamps, opposing conveyors, active glass, moving chair and stairwell checkpoint. No teleport, debug flight, ability, disabled hazard or scene edit. Story components remain enabled." }, Formatting.Indented);
        File.WriteAllText("verification/d1-lower-route/verification.json", json);
        return json;
    }
}
