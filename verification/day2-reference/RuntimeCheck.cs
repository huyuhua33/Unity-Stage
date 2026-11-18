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
using Object = UnityEngine.Object;

public static class RuntimeCheck
{
    static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    static T Read<T>(object instance, string field) => (T)instance.GetType()
        .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(instance);
    static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        double deadline = UnityEditor.EditorApplication.timeSinceStartup + seconds + 10;
        while (Time.time < until)
        {
            Require(UnityEditor.EditorApplication.timeSinceStartup < deadline, "Player loop stalled.");
            await Task.Delay(12);
        }
    }
    public static async Task<string> Run()
    {
        var motor = Object.FindAnyObjectByType<PlatformerMotor>();
        var input = motor.GetComponent<PlatformerInput>();
        var playerInput = motor.GetComponent<PlayerInput>();
        var actor = motor.GetComponent<CharacterAbilityController>();
        var progress = motor.GetComponent<LevelProgressController>();
        var errors = new List<string>();
        var checks = new List<string>();
        Application.LogCallback log = (message, trace, kind) =>
        { if (kind == LogType.Error || kind == LogType.Exception || kind == LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += log;
        playerInput.DeactivateInput();
        string result;
        try
        {
            ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default);
            await Wait(0.35f);
            int frame = Time.frameCount;
            await Wait(0.15f);
            Require(Time.frameCount > frame && motor.IsGrounded, "Start floor or running frames failed.");
            var beers = Object.FindObjectsByType<Day3Bottle>().OrderBy(b => b.name).ToArray();
            Require(beers.Length == 10, "Expected ten runtime pickups.");
            foreach (var beer in beers)
            {
                motor.Respawn(new Vector2(1.25f, 2.02f));
                progress.Respawn();
                await Wait(0.15f);
                Require(actor.Grade == 0 && actor.WorldGrade == 0, "Reset did not clear grade.");
                Require(beers.All(b => Read<SpriteRenderer>(b, "visual").enabled), "Reset did not restore every beer.");
                motor.Respawn((Vector2)beer.transform.position + Vector2.up * 0.85f);
                await Wait(0.18f);
                Require(actor.Grade == 1 && !Read<SpriteRenderer>(beer, "visual").enabled,
                    "Real trigger pickup failed for " + beer.name + "; actor=" + motor.Position);
                checks.Add(beer.name + ": real physics pickup, grade increase and respawn reset PASS");
            }
            ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default);
            await Wait(0.2f);
            motor.Respawn(new Vector2(16.5f, 2.02f));
            await Wait(0.3f);
            Require(motor.Position.x > 16f && !motor.GetComponent<CharacterHazardResponse>().IsReacting,
                "Old Drunk location still has contact hazard.");
            motor.Respawn(new Vector2(80.5f, 2.02f));
            await Wait(0.25f);
            var drunk = Object.FindObjectsByType<Animator>().Single(a => a.name == "Drunk");
            var sister = Object.FindObjectsByType<Animator>().Single(a => a.name == "Amitabha Sister");
            var visual = drunk.transform.Find("Visual");
            motor.Respawn((Vector2)visual.position + Vector2.up * 0.8f);
            await Wait(0.15f);
            Require(motor.GetComponent<CharacterHazardResponse>().IsReacting || motor.Position.x < 82f,
                "Moved Drunk trigger did not react.");
            await Wait(1.5f);
            Require(Mathf.Abs(motor.Position.x - 80.5f) < 0.3f && actor.Grade == 0,
                "Moved Drunk did not return the runner to checkpoint 5.");
            checks.Add("Moved Drunk: old spot safe, animated trigger contacts at shop, checkpoint 5 recovery PASS");
            var bike = sister.transform.Find("Visual");
            var framesDrunk = new HashSet<string>();
            var framesSister = new HashSet<string>();
            var samples = new List<float>();
            float until = Time.time + 2f;
            while (Time.time < until)
            {
                framesDrunk.Add(visual.GetComponent<SpriteRenderer>().sprite.name);
                framesSister.Add(bike.GetComponent<SpriteRenderer>().sprite.name);
                samples.Add(bike.position.x);
                Require(bike.position.x >= sister.transform.position.x - 0.02f &&
                    bike.position.x <= sister.transform.position.x + 3.77f &&
                    Mathf.Abs(bike.position.y - 1.25f) < 0.001f, "Cyclist moved off final street.");
                await Wait(0.06f);
            }
            Require(framesSister.Count >= 6 && samples.Max() - samples.Min() > 0.5f,
                "Cyclist animation or motion failed.");
            Require(drunk.enabled && drunk.runtimeAnimatorController != null && visual.GetComponent<BoxCollider2D>().isTrigger,
                "Drunk animation/contact configuration lost.");
            checks.Add("Final-room cyclist: native animation, moving patrol within road bounds and original feet height PASS");
            Require(errors.Count == 0, "Runtime errors: " + string.Join("; ", errors));
            ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default);
            await Wait(0.25f);
            result = "PASS\n" + string.Join("\n", checks) + "\nNo runtime errors during verification.";
        }
        catch (Exception e) { result = "FAIL: " + e + "\n" + string.Join("\n", checks); }
        finally
        {
            playerInput.ActivateInput();
            Application.logMessageReceived -= log;
        }
        File.WriteAllText("verification/day2-reference/runtime-verification.txt", result);
        return result;
    }
}
