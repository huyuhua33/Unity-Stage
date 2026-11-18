using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem;

public static class VerifyDrunkContact
{
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Press(IObservable<Unit> stream) => ((IObserver<Unit>)stream).OnNext(Unit.Default);
    private static void Move(PlatformerInput input, float x) => typeof(PlatformerInput).GetProperty("Direction").SetValue(input, new Vector2(x, 0f));
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(12);
    }

    public static async Task<string> Run()
    {
        Application.runInBackground = true;
        Time.maximumDeltaTime = 0.05f;
        var progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
        var motor = progress.GetComponent<PlatformerMotor>();
        var input = progress.GetComponent<PlatformerInput>();
        var abilities = progress.GetComponent<CharacterAbilityController>();
        var playerInput = progress.GetComponent<PlayerInput>();
        var drunk = GameObject.Find("Drunk");
        var animator = drunk.GetComponent<Animator>();
        var visual = drunk.transform.Find("Visual");
        var collider = visual.GetComponent<BoxCollider2D>();
        var checks = new List<string>();
        int contacts = 0;
        bool observing = false;
        Action respawn = () =>
        {
            if (!observing) return;
            contacts++;
        };
        motor.Respawned += respawn;
        playerInput.DeactivateInput();
        string result;
        try
        {
            Move(input, 0f); Press(input.RestartPressed); await Wait(0.25f);
            float until = Time.time + 22f;
            while (Time.time < until)
            {
                float phase = Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime * 20f, 20f);
                if (phase >= 3f && phase < 3.5f) break;
                await Task.Delay(12);
            }
            Require(Time.time < until, "Drunk never reached a native rest.");
            Require(collider.isTrigger && collider.attachedRigidbody.bodyType == RigidbodyType2D.Kinematic,
                "Missing moving trigger configuration.");
            Require(Vector2.Distance(collider.attachedRigidbody.position, visual.position) < 0.05f,
                "Physics body does not follow the animated visual.");

            motor.Respawn(new Vector2(drunk.transform.position.x, 2.02f));
            contacts = 0; observing = true;
            await Wait(0.18f);
            Require(contacts == 0 && motor.Position.x > 15f, "Invisible hazard stayed at the static placement anchor.");
            observing = false;
            checks.Add("The static placement anchor is safe when the drunk has moved away; the trigger tracks the animated body.");

            motor.Respawn(new Vector2(visual.position.x - 1.3f, 2.02f));
            abilities.TrySetGrade(1);
            contacts = 0; observing = true; Move(input, 1f);
            until = Time.time + 2f;
            while (contacts == 0 && Time.time < until) await Task.Delay(12);
            Move(input, 0f); observing = false; await Wait(0.25f);
            Require(contacts == 1 && motor.Position.x < 2f && motor.IsGrounded && abilities.Grade == 0,
                "Walking into a resting drunk did not trigger the shared obstacle/reset response.");
            checks.Add("Walking into a resting drunk fires one real contact respawn, clears drunkenness and returns to the supported start.");

            motor.Respawn(new Vector2(20.5f, 2.02f)); await Wait(0.25f);
            until = Time.time + 22f;
            while (Time.time < until)
            {
                float phase = Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime * 20f, 20f);
                if (phase >= 7.2f && phase < 7.8f) break;
                await Task.Delay(12);
            }
            Require(Time.time < until, "Drunk never reached a native walking interval.");
            motor.Respawn(new Vector2(visual.position.x + 1.3f, 2.02f));
            contacts = 0; observing = true; Move(input, -1f);
            until = Time.time + 2f;
            while (contacts == 0 && Time.time < until) await Task.Delay(12);
            Move(input, 0f); observing = false; await Wait(0.25f);
            Require(contacts == 1 && Mathf.Abs(motor.Position.x - 20.5f) < 0.1f && motor.IsGrounded,
                "Contact with a moving drunk did not restore the most recent checkpoint.");
            checks.Add("Contact with the walking drunk follows its current position and restores room 2's checkpoint.");
            Press(input.RestartPressed); await Wait(0.25f);
            Require(motor.Position.x < 2f && motor.IsGrounded, "Restart failed after drunk contact.");
            result = "PASS\n" + string.Join("\n", checks);
        }
        catch (Exception error) { result = "FAIL: " + error + "\n" + string.Join("\n", checks); }
        finally
        {
            observing = false;
            motor.Respawned -= respawn;
            Move(input, 0f);
            playerInput.ActivateInput();
        }
        File.WriteAllText("verification/day2-npcs/drunk-contact-verification.txt", result);
        return result;
    }
}
