using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using OverMyDeadBody;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem;

public static class PlayStage
{
    private static PlatformerMotor motor;
    private static PlatformerInput input;
    private static LevelProgressController progress;
    private static readonly List<string> Checks = new List<string>();
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message + " at " + motor.Position);
    }
    private static T Read<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Move(float x) => typeof(PlatformerInput).GetProperty("Direction").SetValue(input, new Vector2(x, 0f));
    private static void Press(IObservable<Unit> stream) => ((IObserver<Unit>)stream).OnNext(Unit.Default);
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(16);
    }
    private static async Task Walk(float x, float seconds = 4f)
    {
        float until = Time.time + seconds;
        while (Mathf.Abs(motor.Position.x - x) > 0.13f && Time.time < until)
        {
            Move(Mathf.Clamp((x - motor.Position.x) * 4f, -1f, 1f));
            await Task.Delay(16);
        }
        Move(0f);
        Require(Mathf.Abs(motor.Position.x - x) < 0.3f, "Could not walk to " + x);
    }
    private static async Task Jump(float x, float floorY, bool doubleJump = false)
    {
        float began = Time.time;
        float startX = motor.Position.x;
        float peak = motor.Position.y;
        Require(motor.IsGrounded, "Jump started without ground toward " + x);
        Press(input.JumpPressed);
        bool air = false;
        while (Time.time - began < 4.5f)
        {
            peak = Mathf.Max(peak, motor.Position.y);
            Move(Mathf.Clamp((x - motor.Position.x) * 4f, -1f, 1f));
            if (doubleJump && !air && Time.time - began > 0.34f)
            {
                Press(input.JumpPressed);
                air = true;
            }
            await Task.Delay(16);
            if (Time.time - began > 0.25f && motor.IsGrounded &&
                Mathf.Abs(motor.Position.x - x) < 0.35f && Mathf.Abs(motor.Position.y - floorY - 0.74f) < 0.45f)
            {
                Move(0f);
                Checks.Add($"Jump {startX:F2} -> {x:F2}, floor {floorY:F2}, air jump={air}");
                return;
            }
        }
        Move(0f);
        throw new Exception($"Could not land at x={x}, floor={floorY}; position={motor.Position}; peak={peak}; grounded={motor.IsGrounded}; checkpoint={Read<int>(progress, "checkpointOrder")}");
    }

    public static async Task<string> Route()
    {
        motor = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>().GetComponent<PlatformerMotor>();
        input = motor.GetComponent<PlatformerInput>();
        progress = motor.GetComponent<LevelProgressController>();
        Checks.Clear();
        motor.GetComponent<PlayerInput>().DeactivateInput();
        Application.runInBackground = true;
        Time.maximumDeltaTime = 0.05f;
        Application.targetFrameRate = 60;
        string result;
        try
        {
            Press(input.RestartPressed);
            await Wait(0.25f);
            Require(motor.IsGrounded, "Player does not stand on the restored start");
            Checks.Add("Player spawns and stands on the visible office floor.");
            await Walk(2.3f);
            await Jump(5.7f, 1.25f);
            await Walk(6.1f);
            await Jump(10.45f, 1.25f, true);
            await Jump(14.65f, 2.5f, true);
            await Jump(18.65f, 1.25f);
            await Walk(21.25f);
            Require(Read<int>(progress, "checkpointOrder") == 1, "Office checkpoint failed");
            Checks.Add("Office checkpoint activates after the opening jumps.");
            await Jump(24.15f, 2.5f, true);
            await Jump(26.65f, 3.75f, true);
            await Jump(29.2f, 5f, true);
            await Jump(32.2f, 5f);
            await Jump(34.65f, 5f);
            await Jump(37.35f, 5f);
            await Walk(41.25f);
            Require(Read<int>(progress, "checkpointOrder") == 2, "Service checkpoint failed");
            Checks.Add("The carton route reaches the service checkpoint without teleporting.");
            motor.GetComponent<OverMyDeadBody.Abilities.CharacterAbilityController>().HandleAction("Drink");
            await Wait(3.15f);
            Require(motor.GetComponent<OverMyDeadBody.Abilities.CharacterAbilityController>().WorldGrade == 1,
                "The office drunk world did not open after three seconds");
            Checks.Add("Drinking changes the office to its authored open-duct world after three seconds.");
            await Walk(43.1f);
            await Walk(44.6f);
            await Wait(0.2f);
            Require(GameObject.Find("Duct Housing").GetComponent<SpriteRenderer>().enabled, "Vent did not reveal the duct");
            await Walk(60f, 7f);
            await Walk(62.8f);
            await Wait(0.5f);
            Require(Read<int>(progress, "checkpointOrder") == 3, "Stairwell checkpoint failed");
            Checks.Add("The vent collapses into the drunk-state duct, and its corridor reaches the stairwell checkpoint.");
            await Jump(66.45f, 2.67f, true);
            await Jump(68.5f, 5.83f, true);
            await Jump(70.7f, 7.53f, true);
            await Jump(74.5f, 8.75f, true);
            float exitTimeout = Time.time + 3f;
            Move(1f);
            while (!Read<bool>(progress, "completed") && Time.time < exitTimeout) await Task.Delay(16);
            Move(0f);
            Require(Read<bool>(progress, "completed"), "Elevator exit failed");
            Require(Read<GameObject>(progress, "completionBanner").activeSelf, "Completion banner failed");
            Checks.Add("Stair ascent reaches the elevator and displays the completion banner.");
            Press(input.RestartPressed);
            await Wait(0.3f);
            Require(!Read<bool>(progress, "completed") && motor.enabled && Read<int>(progress, "checkpointOrder") == 0, "Restart failed");
            Require(motor.Position.x < 2f && motor.IsGrounded, "Restart did not return to the start floor");
            Checks.Add("Restart clears completion and checkpoints and restores the stage.");
            result = "PASS\n" + string.Join("\n", Checks);
        }
        catch (Exception error)
        {
            result = "FAIL: " + error + "\n" + string.Join("\n", Checks);
        }
        finally
        {
            Move(0f);
            motor.GetComponent<PlayerInput>().ActivateInput();
        }
        File.WriteAllText("verification/stage-one-repair/route-verification.txt", result);
        return result;
    }

}
