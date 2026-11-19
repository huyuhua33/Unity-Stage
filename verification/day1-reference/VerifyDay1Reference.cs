using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

public static class VerifyDay1Reference
{
    private static readonly PropertyInfo Direction = typeof(PlatformerInput).GetProperty("Direction");
    private static PlatformerMotor motor;
    private static PlatformerInput input;
    private static readonly List<string> checks = new List<string>();

    private static void Move(float x) => Direction.SetValue(input, new Vector2(x, 0f));
    private static void Jump() => ((IObserver<UniRx.Unit>)input.JumpPressed).OnNext(UniRx.Unit.Default);
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message + " Position=" + motor.Position + " velocity=" + motor.Velocity);
        checks.Add(message);
    }
    private static async Task Wait(float seconds)
    {
        float end = Time.time + seconds;
        var watchdog = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < end)
        {
            if (watchdog.Elapsed.TotalSeconds > seconds + 6) throw new Exception("Editor player loop stopped.");
            await Task.Delay(10);
        }
    }
    private static async Task Place(float x, float y)
    {
        Move(0);
        motor.GetComponent<CharacterHazardResponse>().CancelReaction();
        motor.Respawn(new Vector2(x, y));
        Physics2D.SyncTransforms();
        await Wait(0.35f);
    }
    private static async Task Hop(float target, bool doubleJump = false, float secondJumpAt = 0.5f)
    {
        float start = Time.time;
        bool airborne = false;
        bool second = false;
        Jump();
        while (Time.time - start < 2.1f)
        {
            Move(Mathf.Clamp((target - motor.Position.x) * 6f, -1f, 1f));
            if (!motor.IsGrounded) airborne = true;
            if (doubleJump && !second && Time.time - start > secondJumpAt)
            {
                Jump();
                second = true;
            }
            if (airborne && motor.IsGrounded && Time.time - start > 0.15f) break;
            await Task.Delay(8);
        }
        Move(0);
        Require(motor.IsGrounded && Mathf.Abs(motor.Position.x - target) < 0.65f,
            "Normal motor lands at route x=" + target.ToString("F2") + (doubleJump ? " with existing double jump." : "."));
        Require(!motor.GetComponent<CharacterHazardResponse>().IsReacting, "The route landing avoids glass and injury.");
    }

    public static async Task<string> Route()
    {
        if (!Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Day1") throw new Exception("Run in Day1 Play mode.");
        checks.Clear();
        motor = Object.FindAnyObjectByType<PlatformerMotor>();
        input = motor.GetComponent<PlatformerInput>();
        var playerInput = motor.GetComponent<PlayerInput>();
        foreach (var story in Object.FindObjectsByType<LevelNarrative>()) story.enabled = false;
        foreach (var story in Object.FindObjectsByType<NarrativePlayer>()) story.Cancel();
        foreach (var cues in Object.FindObjectsByType<NarrativeCharacterCues>()) cues.enabled = false;
        playerInput.DeactivateInput();
        ((IObserver<UniRx.Unit>)input.RestartPressed).OnNext(UniRx.Unit.Default);
        foreach (var obstacle in Object.FindObjectsByType<StageBreakaway>()) obstacle.ResetObstacle();
        foreach (var obstacle in Object.FindObjectsByType<StageFallingLight>()) obstacle.ResetObstacle();
        int startFrame = Time.frameCount;
        try
        {
            await Place(2.1f, 1.6f);
            Require(motor.IsGrounded && Mathf.Abs(motor.Position.y - 1.365f) < 0.08f, "The real capsule stands on the illustrated ground at pixel 680.");
            await Hop(5.95f);
            await Hop(10.6f);
            // The 40-pixel decorative gap between these two glass groups is
            // narrower than the capsule. Use the existing double jump to pass it.
            await Hop(19.0f, true);

            await Place(21.25f, 1.6f);
            await Hop(24.33594f);
            await Hop(26.89844f);
            await Hop(29.36719f);
            await Hop(32.17969f);
            await Hop(34.67969f);
            await Hop(37.55f);
            Require(motor.Position.y > 5.6f, "The five carton groups form a playable route onto the service ledge.");

            await Place(41.25f, 5.9f);
            float until = Time.time + 1.8f;
            Move(1);
            while (motor.Position.x < 47f && Time.time < until) await Task.Delay(10);
            Move(0);
            var tunnel = Object.FindAnyObjectByType<StageSecretTunnel>();
            Require(motor.Position.x > 46f && motor.Position.y > 5f && tunnel.IsRevealed,
                "The real capsule walks off the service ledge, across the vent and into the contact-revealed corridor.");

            await Place(45.5f, 2.7f);
            float before = motor.Position.x;
            await Wait(0.22f);
            Require(motor.IsGrounded && motor.Position.x < before - 0.2f, "The west conveyor visibly supports and carries the player left.");
            await Place(46.7f, 2.8f);
            Move(1);
            float beltLimit = Time.time + 2f;
            while (motor.Position.x < 47.65f && Time.time < beltLimit) await Task.Delay(8);
            await Hop(51.85f, true, 0.34f);
            Require(motor.Position.y > 1.75f, "The existing double jump crosses the glass between the conveyors.");

            await Place(62.8f, 1.7f);
            await Hop(65.7f);
            await Hop(68.1f, true);
            await Hop(71.6f, true);
            await Hop(75.5f, true);
            Require(motor.Position.y > 9f, "The lower, breakaway middle and upper stairs connect to the elevator landing.");

            var progress = motor.GetComponent<LevelProgressController>();
            var eventData = new SerializedObject(progress).FindProperty("onCompleted.m_PersistentCalls.m_Calls");
            Require(eventData.arraySize == 1 && eventData.GetArrayElementAtIndex(0).FindPropertyRelative("m_Target").objectReferenceValue is SceneFlowManager,
                "The elevator preserves its scene-local transition to the next level.");
            return Save("route", true, startFrame, null);
        }
        catch (Exception e)
        {
            Save("route", false, startFrame, e.ToString());
            throw;
        }
        finally
        {
            Move(0);
            playerInput.ActivateInput();
        }
    }

    public static async Task<string> Mechanisms()
    {
        checks.Clear();
        motor = Object.FindAnyObjectByType<PlatformerMotor>();
        input = motor.GetComponent<PlatformerInput>();
        var actor = motor.GetComponent<CharacterAbilityController>();
        var playerInput = motor.GetComponent<PlayerInput>();
        playerInput.DeactivateInput();
        ((IObserver<UniRx.Unit>)input.RestartPressed).OnNext(UniRx.Unit.Default);
        int startFrame = Time.frameCount;
        try
        {
            await Place(2.1f, 1.6f);
            Require(actor.TrySetGrade(1), "The first-level loadout still accepts drinking.");
            await Wait(3.2f);
            Require(actor.WorldGrade == 1 && motor.IsGrounded, "The three-second world delay preserves the illustrated ground.");

            await Place(4.1f, 1.45f);
            Require(motor.GetComponent<CharacterHazardResponse>().IsReacting, "The repositioned glass still triggers its actual injury animation.");
            var glassClip = (AnimationClip)new SerializedObject(motor.GetComponent<CharacterHazardResponse>()).FindProperty("glassDeath").objectReferenceValue;
            await Wait(glassClip.length + 0.2f);
            Require(!motor.GetComponent<CharacterHazardResponse>().IsReacting && actor.Grade == 0, "Glass death respawns and clears drunkenness.");

            var carton = Object.FindObjectsByType<StageBreakaway>().Single(c => c.name == "Carton 01");
            carton.ResetObstacle();
            await Place(24.33594f, 3.7f);
            await Wait(0.45f);
            Require(!carton.GetComponent<BoxCollider2D>().enabled, "Paired carton artwork still collapses after a real landing.");
            carton.ResetObstacle();
            Require(carton.GetComponent<BoxCollider2D>().enabled, "Carton reset restores the complete paired support.");

            var platform = GameObject.Find("Moving Platform").GetComponent<PlatformSurface2D>();
            Vector2 first = platform.transform.position;
            float movementLimit = Time.time + 1.5f;
            while (Mathf.Abs(platform.transform.position.x - first.x) < 0.2f && Time.time < movementLimit) await Wait(0.05f);
            Require(Mathf.Abs(platform.transform.position.x - first.x) > 0.1f, "The relocated moving platform continues its horizontal route.");
            var movingBox = platform.GetComponent<BoxCollider2D>();
            float stairBottom = GameObject.Find("Breakaway Middle Stair").GetComponents<BoxCollider2D>().Min(b => b.bounds.min.y);
            Require(movingBox.bounds.max.y < stairBottom, "The moving platform stays below the middle-stair collision lane.");
            await Place(platform.transform.position.x, platform.transform.position.y + 1.1f);
            float riderStart = motor.Position.x;
            float platformStart = platform.transform.position.x;
            float ridingLimit = Time.time + 1.5f;
            while (Mathf.Abs(platform.transform.position.x - platformStart) < 0.25f && Time.time < ridingLimit) await Wait(0.05f);
            float carried = motor.Position.x - riderStart;
            float platformDelta = platform.transform.position.x - platformStart;
            Require(motor.IsGrounded && Mathf.Abs(carried - platformDelta) < 0.15f,
                "The relocated moving platform carries the real player without sliding off.");

            var lamp = GameObject.Find("West Tube").GetComponent<StageFallingLight>();
            lamp.ResetObstacle();
            float lampY = lamp.transform.position.y;
            await Place(lamp.transform.position.x, 2.7f);
            await Wait(1.4f);
            Require(!lamp.GetComponent<SpriteRenderer>().enabled || lamp.transform.position.y < lampY - 0.5f,
                "The aligned tube still warns, falls and shatters near the player.");
            var progress = motor.GetComponent<LevelProgressController>();
            progress.SetRoomCheckpoint(GameObject.Find("Stairwell Checkpoint").transform, "Validation");
            progress.Respawn();
            await Wait(0.3f);
            Require(motor.IsGrounded && motor.Position.x > 62.9f && motor.Position.x < 63.1f &&
                !motor.GetComponent<CharacterHazardResponse>().IsReacting,
                "The stairwell checkpoint respawns the capsule safely clear of the chair and glass.");
            return Save("mechanisms", true, startFrame, null);
        }
        catch (Exception e)
        {
            Save("mechanisms", false, startFrame, e.ToString());
            throw;
        }
        finally
        {
            Move(0);
            playerInput.ActivateInput();
        }
    }

    public static async Task<string> ConveyorProbe()
    {
        checks.Clear();
        motor = Object.FindAnyObjectByType<PlatformerMotor>();
        input = motor.GetComponent<PlatformerInput>();
        motor.GetComponent<PlayerInput>().DeactivateInput();
        foreach (var story in Object.FindObjectsByType<LevelNarrative>()) story.enabled = false;
        foreach (var story in Object.FindObjectsByType<NarrativePlayer>()) story.Cancel();
        foreach (var cues in Object.FindObjectsByType<NarrativeCharacterCues>()) cues.enabled = false;
        await Place(46.7f, 2.8f);
        Move(1);
        float limit = Time.time + 3f;
        while (motor.Position.x < 47.65f && Time.time < limit) await Task.Delay(8);
        var trace = new List<string>();
        float start = Time.time;
        Jump();
        bool second = false;
        try
        {
            while (Time.time - start < 1.1f)
            {
                float elapsed = Time.time - start;
                Move(Mathf.Clamp((51.85f - motor.Position.x) * 6f, -1f, 1f));
                if (elapsed > 0.34f && !second) { Jump(); second = true; }
                trace.Add(elapsed.ToString("F3") + " " + motor.Position.ToString("F3") + " " + motor.Velocity.ToString("F3") + " ground=" + motor.IsGrounded + " injury=" + motor.GetComponent<CharacterHazardResponse>().IsReacting);
                await Wait(0.04f);
            }
            File.WriteAllText("verification/day1-reference/conveyor-trace.txt", string.Join("\n", trace));
            Require(motor.Position.x > 51.1f && motor.IsGrounded, "Low-ceiling double jump reaches the east conveyor.");
            return string.Join("\n", trace);
        }
        finally { Move(0); motor.GetComponent<PlayerInput>().ActivateInput(); }
    }

    public static async Task<string> StairProbe()
    {
        checks.Clear();
        motor = Object.FindAnyObjectByType<PlatformerMotor>();
        input = motor.GetComponent<PlatformerInput>();
        motor.GetComponent<PlayerInput>().DeactivateInput();
        foreach (var story in Object.FindObjectsByType<LevelNarrative>()) story.enabled = false;
        foreach (var story in Object.FindObjectsByType<NarrativePlayer>()) story.Cancel();
        foreach (var cues in Object.FindObjectsByType<NarrativeCharacterCues>()) cues.enabled = false;
        var chair = GameObject.Find("Rolling Swivel Chair");
        chair.SetActive(false);
        foreach (var obstacle in Object.FindObjectsByType<StageBreakaway>()) obstacle.ResetObstacle();
        try
        {
            await Place(62.8f, 1.7f);
            Require(motor.Position.x > 62f && motor.IsGrounded, "Stair approach is safe before jumping.");
            await Hop(65.7f);
            await Hop(68.1f, true);
            await Hop(71.6f, true);
            await Hop(75.5f, true);
            return string.Join("\n", checks);
        }
        finally { Move(0); chair.SetActive(true); motor.GetComponent<PlayerInput>().ActivateInput(); }
    }

    private static string Save(string name, bool passed, int startFrame, string error)
    {
        string result = JsonConvert.SerializeObject(new { passed, startFrame, endFrame = Time.frameCount, checks, error,
            scope = "Real player physics with programmatic movement/jump events; repositioning between sections. Desktop keyboard focus and a continuous unassisted full-level run are not covered." }, Formatting.Indented);
        File.WriteAllText("verification/day1-reference/" + name + "-verification.json", result);
        return result;
    }
}
