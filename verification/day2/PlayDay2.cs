using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem;

public static class PlayDay2
{
    private static PlatformerMotor motor;
    private static PlatformerInput input;
    private static LevelProgressController progress;
    private static CharacterAbilityController actor;
    private static readonly List<string> Checks = new List<string>();
    private static readonly List<string> Errors = new List<string>();
    private static T Read<T>(object owner, string field) => (T)owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message + " at " + motor.Position + "; grade=" + actor.Grade + "/" + actor.WorldGrade); }
    private static void Move(float x) => typeof(PlatformerInput).GetProperty("Direction").SetValue(input, new Vector2(x, 0f));
    private static void Press(IObservable<Unit> stream) => ((IObserver<Unit>)stream).OnNext(Unit.Default);
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(12);
    }
    private static void Log(string condition, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Errors.Add(condition);
    }
    private static void Setup()
    {
        progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
        motor = progress.GetComponent<PlatformerMotor>();
        input = progress.GetComponent<PlatformerInput>();
        actor = progress.GetComponent<CharacterAbilityController>();
        motor.GetComponent<PlayerInput>().DeactivateInput();
        Application.runInBackground = true;
        Time.maximumDeltaTime = 0.05f;
        Application.targetFrameRate = 60;
        Checks.Clear(); Errors.Clear();
        Application.logMessageReceived += Log;
        Move(0f);
    }
    private static void Teardown()
    {
        Move(0f);
        motor.GetComponent<PlayerInput>().ActivateInput();
        Application.logMessageReceived -= Log;
    }
    private static void Place(Vector2 position)
    {
        actor.Body.position = position;
        actor.Body.linearVelocity = Vector2.zero;
        actor.transform.position = new Vector3(position.x, position.y, actor.transform.position.z);
    }
    private static async Task Restart()
    {
        Move(0f); Press(input.RestartPressed); await Wait(0.3f);
    }
    private static void Check(string message) { Checks.Add(message); File.WriteAllText("verification/day2/progress.txt", string.Join("\n", Checks)); }

    public static async Task<string> Systems()
    {
        Setup(); string result;
        try
        {
            await Restart();
            Require(motor.IsGrounded && motor.Position.x < 2f && actor.MaximumGrade == 2, "Spawn/loadout failed");
            Check("Spawn is supported by the visible floor; shared loadout caps drunkenness at grade 2.");
            var electric = UnityEngine.Object.FindObjectsByType<Day2ElectricHazard>(FindObjectsInactive.Include).Single(h => h.name == "Training Wire");
            electric.ResetObstacle();
            motor.Respawn(new Vector2(11.75f, 3.865f));
            await Wait(0.25f);
            Require(!electric.IsPowered && motor.Position.x > 11f && motor.IsGrounded, "Unpowered wire should be passable");
            float until = Time.time + 3.5f;
            while (motor.Position.x > 2f && Time.time < until) await Task.Delay(12);
            Require(motor.Position.x < 2f, "Powered contact did not respawn the runner");
            Check("Unpowered wire is passable; the real power cycle kills on contact and respawns at the checkpoint.");
            electric.ResetObstacle(); await Wait(2.32f);
            Require(electric.IsPowered && Read<Collider2D>(electric, "hitbox").enabled, "Powered hitbox failed");
            var visual = Read<SpriteRenderer>(electric, "visual"); var frame = visual.sprite;
            await Wait(0.13f);
            Require(visual.sprite != frame, "Imported electricity frames are not animating");
            Check("Electricity uses the imported animation frames and enables its hazard trigger only while powered.");

            await Restart();
            motor.Respawn(new Vector2(18.5f, 2.02f)); await Wait(0.15f);
            Require(actor.Grade == 1 && actor.WorldGrade == 0 && actor.IsWorldPending, "Beer did not start delayed world change");
            var beer = UnityEngine.Object.FindObjectsByType<Day3Bottle>().OrderBy(b => b.transform.position.x).First();
            Require(!Read<SpriteRenderer>(beer, "visual").enabled, "Beer pickup did not hide");
            await Wait(2.6f); Require(actor.WorldGrade == 0, "World changed before three seconds");
            await Wait(0.55f); Require(actor.WorldGrade == 1 && !actor.IsWorldPending, "Delayed drunk world did not settle");
            Check("Touching the imported beer changes grade immediately and terrain after three seconds.");

            Place(new Vector2(84f, 1.365f)); await Wait(0.3f);
            Require(motor.IsGrounded, "Lowered shop road does not support the runner");
            Require(actor.TrySetGrade(0), "Cannot sober up"); await Wait(3.2f);
            var shop = UnityEngine.Object.FindObjectsByType<WorldStageObject>().Single(w => w.name == "Sober" && w.transform.parent.name == "Shop Lowered Road");
            Require(shop.IsDeferred && actor.IsWorldPending && motor.IsGrounded && motor.Position.x > 83f, "Road materialized through runner or removed lower support");
            Press(input.JumpPressed); await Wait(0.4f);
            Require(!shop.IsDeferred && !actor.IsWorldPending, "Raised road did not settle after runner jumped clear");
            await Wait(0.7f);
            Require(motor.IsGrounded && motor.Position.y > 1.9f, "Runner did not land on restored shop road");
            Check("Sobering on a lowered road preserves support, defers the new upper strip, then safely restores it after a jump.");

            motor.Respawn(new Vector2(100.5f, 2.02f)); await Wait(0.25f);
            Require(Read<int>(progress, "checkpointOrder") == 5, "Room checkpoint failed");
            Place(new Vector2(100.5f, -4f)); await Wait(0.3f);
            Require(Mathf.Abs(motor.Position.x - 100.5f) < 0.1f && motor.IsGrounded, "Fall recovery did not use checkpoint");
            Check("Room checkpoints and fall recovery return to a supported safe position.");

            await Restart();
            var cart = UnityEngine.Object.FindObjectsByType<ShuttlePlatform2D>().Single(c => c.name == "West Ferry");
            cart.ResetShuttle(); await Wait(1f);
            motor.Respawn((Vector2)cart.transform.position + new Vector2(0f, 0.78f)); await Wait(0.2f);
            Require(motor.IsGrounded, "Cannot stand on cart");
            float playerX = motor.Position.x, cartX = cart.transform.position.x;
            await Wait(0.65f);
            float playerDelta = motor.Position.x - playerX, cartDelta = cart.transform.position.x - cartX;
            Require(cartDelta > 0.5f && Mathf.Abs(playerDelta - cartDelta) < 0.18f, "Cart does not carry idle runner");
            Check($"Moving cart carries the idle runner: cart={cartDelta:F2}, runner={playerDelta:F2} world units.");

            motor.Respawn(new Vector2(159f, 2.02f)); await Wait(0.2f);
            Require(Read<bool>(progress, "completed") && Read<GameObject>(progress, "completionBanner").activeSelf, "Exit or completion UI failed");
            await Restart();
            Require(!Read<bool>(progress, "completed") && motor.enabled && motor.IsGrounded && motor.Position.x < 2f && Read<int>(progress, "checkpointOrder") == 0 && actor.Grade == 0 && actor.WorldGrade == 0, "Restart failed");
            Require(UnityEngine.Object.FindObjectsByType<Day3Bottle>().All(b => Read<SpriteRenderer>(b, "visual").enabled), "Restart did not restore beer");
            Check("Exit displays completion; R restores controls, start, checkpoints, grade, world and pickups.");
            Require(Errors.Count == 0, "Runtime errors: " + string.Join(";", Errors));
            result = "PASS\n" + string.Join("\n", Checks) + "\nNo runtime errors during verification.";
        }
        catch (Exception e) { result = "FAIL: " + e + "\n" + string.Join("\n", Checks); }
        finally { Teardown(); }
        File.WriteAllText("verification/day2/systems-verification.txt", result);
        return result;
    }

    private static async Task Walk(float target, float timeout = 8f)
    {
        float until = Time.time + timeout;
        while (Mathf.Abs(motor.Position.x - target) > 0.12f && Time.time < until)
        {
            Move(Mathf.Clamp((target - motor.Position.x) * 4f, -1f, 1f));
            await Task.Delay(12);
        }
        Move(0f);
        Require(Mathf.Abs(motor.Position.x - target) < 0.3f, "Cannot walk to " + target);
    }

    private static async Task Jump(float target, bool doubleJump = false)
    {
        Require(motor.IsGrounded, "Jump needs ground toward " + target);
        float began = Time.time;
        bool air = false;
        Press(input.JumpPressed);
        while (Time.time - began < 5f)
        {
            Move(Mathf.Clamp((target - motor.Position.x) * 4f, -1f, 1f));
            if (doubleJump && !air && Time.time - began > 0.34f) { Press(input.JumpPressed); air = true; }
            await Task.Delay(12);
            if (motor.IsGrounded && Time.time - began > 0.25f && Mathf.Abs(motor.Position.x - target) < 0.3f)
            { Move(0f); return; }
        }
        throw new Exception("Cannot land toward " + target + " from jump; position=" + motor.Position + ", ground=" + motor.IsGrounded);
    }

    private static async Task Ride(string name, float stopX, params float[] hopAt)
    {
        var cart = UnityEngine.Object.FindObjectsByType<ShuttlePlatform2D>().Single(c => c.name == name);
        float home = Read<float>(cart, "home");
        float until = Time.time + 18f;
        Move(0f);
        while (!(cart.Velocity.x > 0f && cart.transform.position.x < home + 0.7f) && Time.time < until) await Task.Delay(12);
        Require(Time.time < until, "Cart did not return for boarding: " + name);
        Require(motor.IsGrounded, "Not grounded at cart boarding: " + name);
        Press(input.JumpPressed);
        float began = Time.time;
        bool air = false, boarded = false;
        while (Time.time - began < 4f)
        {
            float error = cart.transform.position.x - motor.Position.x;
            Move(Mathf.Clamp((error * 5f + cart.Velocity.x) / 6f, -1f, 1f));
            if (!air && Time.time - began > 0.34f) { Press(input.JumpPressed); air = true; }
            await Task.Delay(12);
            if (Time.time - began > 0.5f && motor.IsGrounded && Mathf.Abs(motor.Position.y - cart.transform.position.y - 0.74f) < 0.2f)
            { boarded = true; break; }
        }
        Require(boarded, "Cannot board " + name + "; cart=" + cart.transform.position);
        Move(0f); Check("Boarded " + name + " using jumps from the road.");
        int hop = 0; float jumpedAt = -100f; bool second = false;
        until = Time.time + 12f;
        while (cart.transform.position.x < stopX && Time.time < until)
        {
            if (hop < hopAt.Length && cart.transform.position.x >= hopAt[hop] && motor.IsGrounded)
            { Press(input.JumpPressed); jumpedAt = Time.time; second = false; hop++; }
            if (Time.time - jumpedAt < 2f && !motor.IsGrounded)
            {
                Move(Mathf.Clamp(((cart.transform.position.x - motor.Position.x) * 5f + cart.Velocity.x) / 6f, -1f, 1f));
                if (!second && Time.time - jumpedAt > 0.34f) { Press(input.JumpPressed); second = true; }
            }
            else Move(0f);
            Require(motor.Position.x > home - 1.5f, "Died while riding " + name);
            await Task.Delay(12);
        }
        Move(0f);
        Require(cart.transform.position.x >= stopX && motor.IsGrounded, "Cart ride failed: " + name);
        Check("Rode " + name + " through the obstacle section.");
    }

    public static async Task<string> Route()
    {
        Setup(); string result;
        try
        {
            await Restart();
            await Walk(14.2f);
            var drunk = GameObject.Find("Drunk").transform.Find("Visual");
            float boardUntil = Time.time + 22f;
            while (drunk.position.x < 17.2f && Time.time < boardUntil) await Task.Delay(12);
            Require(drunk.position.x >= 17.2f, "Drunk did not leave room for the opening jump");
            await Walk(14.9f);
            await Jump(18.8f, true);
            await Walk(21.3f);
            Require(actor.Grade == 1, "First roadside beer was not collected");
            Check("Waited for the moving drunk hazard, jumped clear, and collected the tutorial beer.");
            await Ride("West Ferry", 30.8f);
            await Jump(32.5f);
            await Walk(45.5f);
            await Jump(48.3f);
            await Walk(61.3f);
            Check("Crossed the raised drunk road and reached the bridge approach.");
            await Ride("Bridge Ferry", 68.8f);
            await Jump(72f);
            await Jump(77.5f, true);
            await Walk(97.2f, 8f);
            await Jump(99.5f);
            await Walk(108.2f);
            await Jump(114.4f, true);
            await Walk(121.3f);
            Check("Crossed the moved bridge, lowered shop road and short street wire.");
            await Ride("Sign Ferry", 137.3f, 124.7f, 129.05f);
            await Jump(138.6f);
            await Walk(141.3f);
            await Ride("Canopy Ferry", 150.05f, 144.7f);
            await Jump(152f);
            await Walk(156.9f);
            await Jump(157.9f);
            float until = Time.time + 3f;
            Move(1f);
            while (!Read<bool>(progress, "completed") && Time.time < until) await Task.Delay(12);
            Move(0f);
            Require(Read<bool>(progress, "completed") && Read<GameObject>(progress, "completionBanner").activeSelf, "Street exit did not complete");
            Require(Read<int>(progress, "checkpointOrder") == 7, "Route did not visit all room checkpoints");
            Check("Reached the eighth-room exit and completion UI through continuous walking, jumping and cart rides; no teleports or god mode.");
            await Restart();
            Require(motor.IsGrounded && motor.Position.x < 2f && !Read<bool>(progress, "completed"), "Post-completion restart failed");
            Require(Errors.Count == 0, "Runtime errors: " + string.Join(";", Errors));
            result = "PASS\n" + string.Join("\n", Checks) + "\nNo runtime errors during verification.";
        }
        catch (Exception e) { result = "FAIL: " + e + "\n" + string.Join("\n", Checks); }
        finally { Teardown(); }
        File.WriteAllText("verification/day2/route-verification.txt", result);
        return result;
    }
}
