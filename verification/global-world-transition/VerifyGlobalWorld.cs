using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyGlobalWorld
{
    const string Folder = "verification/global-world-transition/";
    static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until)
        {
            if (watch.Elapsed.TotalSeconds > seconds + 10f) throw new Exception("Player loop stalled.");
            await Task.Delay(10);
        }
    }
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new Exception("Requires Play Mode.");
        var results = new List<object>();
        var checks = new List<string>();
        Action<bool, string> check = (value, message) => { if (!value) throw new Exception(message); checks.Add(message); };
        try
        {
            foreach (string sceneName in new[] { "Day1", "Day2", "JumpPractice", "SkillSandbox", "Day3" })
            {
                if (SceneManager.GetActiveScene().name != sceneName)
                    await EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + sceneName + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                await Wait(0.06f);
                var actor = Object.FindAnyObjectByType<CharacterAbilityController>();
                foreach (var narrative in Object.FindObjectsByType<LevelNarrative>()) { narrative.enabled = false; narrative.Player.Cancel(); }
                foreach (var tutorial in Object.FindObjectsByType<FirstDrinkTutorial>()) tutorial.enabled = false;
                actor.GetComponent<CharacterHazardResponse>().CancelReaction();
                var input = actor.GetComponent<PlatformerInput>();
                input.SetOverride(true); input.Feed(0f, false);
                actor.ResetRuntime(); actor.Body.gravityScale = 0f;
                var worlds = new List<int>();
                var commits = new List<float>();
                actor.WorldStageChanged += value => { worlds.Add(value); commits.Add(Time.time); };
                int expected;
                float started;
                if (sceneName == "Day3")
                {
                    var room = Object.FindObjectsByType<Day3Room>().Single(r => r.id == "L3-1");
                    var bottles = room.GetComponentsInChildren<Day3AnchorBottle>().OrderBy(b => b.transform.position.x).ToArray();
                    check(bottles.Length >= 2, "D3 has two real starting bottle anchors.");
                    var bodies = actor.GetComponent<Day3BodyController>();
                    foreach (var bottle in bottles) bottle.ResetBottle();
                    actor.Motor.Relocate(bottles[0].WakePosition); Physics2D.SyncTransforms();
                    started = Time.time;
                    await Wait(0.06f);
                    check(actor.Grade == 1 && bodies.HasAnchor && actor.WorldGrade == 0, "D3 real bottle pickup changes the actor immediately.");
                    actor.Motor.Relocate(new Vector2(6.5f, 7.5f));
                    check(bodies.UseBody() && actor.Grade == 0 && actor.IsWorldPending && bodies.BodyCount == 1,
                        "D3 body return consumes the grade without cancelling the pending world queue.");
                    actor.Motor.Relocate(bottles[1].WakePosition); Physics2D.SyncTransforms();
                    await Wait(0.06f);
                    check(actor.Grade == 1 && bodies.HasAnchor && actor.IsWorldPending,
                        "D3 immediately collects another real anchor while world changes are queued.");
                    check(bodies.RecallLast() && bodies.BodyCount == 0 && actor.IsWorldPending,
                        "D3 body recall preserves the queued visual/map changes.");
                    actor.Motor.Relocate(new Vector2(6.5f, 7.5f));
                    expected = 1;
                }
                else
                {
                    actor.Motor.Relocate(new Vector2(5f, 8f));
                    started = Time.time;
                    actor.HandleAction("Drink"); actor.HandleAction("Drink");
                    expected = Mathf.Min(2, actor.MaximumGrade);
                    check(actor.Grade == expected && actor.WorldGrade == 0 && actor.IsWorldDelayPending,
                        sceneName + ": repeated drinking is immediate during a pending world change.");
                }
                await Wait(0.25f);
                check(actor.WorldGrade == 0 && actor.IsWorldDelayPending, sceneName + ": world changes remain separate from the actor.");
                float timeout = Time.time + 1f;
                while (actor.IsWorldDelayPending && Time.time < timeout) await Wait(0.02f);
                check(actor.WorldGrade == expected && !actor.IsWorldDelayPending && commits.Count > 0,
                    sceneName + ": world commits the expected grade.");
                float elapsed = commits.Last() - started;
                check(elapsed >= 0.77f && elapsed < 1f, sceneName + ": actual player-loop world changes finish within one second.");
                if (sceneName == "Day3") check(worlds.SequenceEqual(new[] { 1, 0, 1 }), "D3 preserves the order of all three queued world changes.");
                var feedback = Object.FindAnyObjectByType<WorldStateFeedback>();
                check(feedback != null, sceneName + ": shared visual feedback is present.");
                await Wait(0.18f);
                var remaining = typeof(WorldStateFeedback).GetField("transitionRemaining", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                check((float)remaining.GetValue(feedback) == 0f, sceneName + ": visual transition fades out within the short pulse.");
                results.Add(new { scene = sceneName, actorGrade = actor.Grade, worldGrade = actor.WorldGrade, elapsed, worldChanges = worlds.ToArray() });
                actor.ResetRuntime();
                check(actor.Grade == 0 && actor.WorldGrade == 0 && !actor.IsWorldPending, sceneName + ": reset clears pending world state.");
            }
            string json = JsonConvert.SerializeObject(new { passed = true, count = checks.Count, results, checks,
                limitations = "Uses all five actual gameplay scenes, controlled actions/relocation and D3 real bottle triggers. This is not continuous full-level traversal." }, Formatting.Indented);
            File.WriteAllText(Folder + "play-verification.json", json);
            return json;
        }
        catch (Exception error)
        {
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, results, checks, error = error.ToString() }, Formatting.Indented));
            throw;
        }
    }
}
