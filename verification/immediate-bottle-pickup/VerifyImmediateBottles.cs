using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyImmediateBottles
{
    const string Folder = "verification/immediate-bottle-pickup/";
    public static Task<string> Baseline() => Verify("baseline");
    public static Task<string> Run() => Verify("play-verification");
    static async Task Wait(float seconds)
    {
        double until = Time.timeAsDouble + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.timeAsDouble < until)
        {
            if (watch.Elapsed.TotalSeconds > seconds + 8) throw new Exception("Player loop stalled.");
            await Task.Delay(10);
        }
    }
    static async Task<string> Verify(string reportName)
    {
        var checks = new List<string>();
        Action<bool, string> check = (value, message) => { if (!value) throw new Exception(message); checks.Add(message); };
        int startFrame = Time.frameCount;
        var story = Object.FindAnyObjectByType<Day2Narrative>();
        var tutorial = Object.FindAnyObjectByType<FirstDrinkTutorial>();
        var actor = Object.FindAnyObjectByType<CharacterAbilityController>();
        var input = actor.GetComponent<PlatformerInput>();
        var progress = actor.GetComponent<LevelProgressController>();
        bool storyEnabled = story.enabled, tutorialEnabled = tutorial.enabled, progressEnabled = progress.enabled;
        float gravity = actor.Body.gravityScale;
        int gradeEvents = 0;
        Action<int> onGrade = _ => gradeEvents++;
        actor.GradeChanged += onGrade;
        Directory.CreateDirectory(Folder);
        try
        {
            check(Application.isPlaying && SceneManager.GetActiveScene().name == "Day2", "Runs in real D2 Play Mode.");
            story.enabled = false; story.Player.Cancel(); tutorial.enabled = false; progress.enabled = false;
            input.SetOverride(true); input.Feed(0f, false);
            actor.GetComponent<CharacterHazardResponse>().CancelReaction();
            actor.ResetRuntime(); actor.Body.gravityScale = 0f;
            var bottles = Object.FindObjectsByType<Day3Bottle>().OrderBy(b => b.name).ToArray();
            check(bottles.Length == 10 && actor.MaximumGrade == 2, "Uses the ten authored D2 bottles and the two-grade cap.");
            foreach (var bottle in bottles) bottle.ResetBottle();
            Func<Day3Bottle, Task> touch = async bottle => {
                Bounds bounds = bottle.GetComponent<Collider2D>().bounds;
                Vector2 offset = actor.Shape.bounds.center - actor.transform.position;
                actor.Motor.Relocate((Vector2)bounds.center - offset);
                actor.Body.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
                await Wait(0.07f);
            };
            await touch(bottles[0]);
            check(bottles[0].IsTaken && !bottles[0].GetComponentInChildren<SpriteRenderer>().enabled && actor.Grade == 1,
                "First real trigger contact immediately consumes the bottle and raises actor grade.");
            check(actor.WorldGrade == 0 && actor.IsWorldDelayPending, "World remains sober while its visual/map delay runs.");
            double firstAt = Time.timeAsDouble;
            await touch(bottles[1]);
            check(Time.timeAsDouble - firstAt < 0.5f, "Second bottle is touched well before the world can change.");
            check(bottles[1].IsTaken && !bottles[1].GetComponentInChildren<SpriteRenderer>().enabled && actor.Grade == 2,
                "Second real trigger contact immediately collects during pending world change.");
            double secondAt = Time.timeAsDouble;
            check(actor.WorldGrade == 0 && actor.IsWorldDelayPending, "Second pickup does not commit terrain early.");
            int changesAtCap = gradeEvents;
            await touch(bottles[2]);
            check(!bottles[2].IsTaken && actor.Grade == 2 && gradeEvents == changesAtCap,
                "Existing full-capacity rule retains the unneeded bottle without restarting the timer.");
            actor.Motor.Relocate(new Vector2(5f, 8f));
            await Wait(0.3f);
            check(actor.WorldGrade == 0 && actor.IsWorldDelayPending, "World still waits for the latest pickup delay.");
            await Wait(0.55f);
            check(actor.WorldGrade == 2 && !actor.IsWorldDelayPending && Time.timeAsDouble - secondAt < 1f,
                "Real player-loop world change commits the latest grade within one second.");
            var changedRoad = Object.FindObjectsByType<WorldStageObject>()
                .Single(w => w.name == "Drunk" && w.transform.parent.name == "Raised Wire Road");
            check(changedRoad.Content.activeSelf, "Real D2 drunk road changes with the committed world state.");
            var feedback = Object.FindAnyObjectByType<WorldStateFeedback>();
            var remaining = typeof(WorldStateFeedback).GetField("transitionRemaining", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            await Wait(0.15f);
            check((float)remaining.GetValue(feedback) == 0f, "World-change screen pulse finishes within its shortened fade.");
            bottles[0].ResetBottle(); bottles[1].ResetBottle();
            check(!bottles[0].IsTaken && bottles[0].GetComponentInChildren<SpriteRenderer>().enabled,
                "Existing bottle reset restores the pickup and its visual.");
            actor.HandleAction("Sober");
            check(actor.Grade == 1 && actor.IsWorldDelayPending, "K still consumes a grade immediately and delays terrain.");
            await touch(bottles[3]);
            check(bottles[3].IsTaken && actor.Grade == 2 && actor.WorldGrade == 2,
                "A new pickup immediately refills the spent grade while K's world change is pending.");
            actor.ResetRuntime();
            check(actor.Grade == 0 && actor.WorldGrade == 0 && !actor.IsWorldPending, "Reset clears grade and pending world state.");
            object deferred = new object();
            actor.SetWorldDeferred(deferred, true);
            await touch(bottles[4]);
            check(bottles[4].IsTaken && actor.Grade == 1, "Terrain safety deferral does not block real bottle pickup.");
            actor.SetWorldDeferred(deferred, false);
            actor.ResetRuntime();
            string json = JsonConvert.SerializeObject(new { passed = true, count = checks.Count, startFrame, endFrame = Time.frameCount, checks,
                limitations = "Uses real authored pickup trigger contacts and controlled actor relocations; does not test continuous full-level traversal." }, Formatting.Indented);
            File.WriteAllText(Folder + reportName + ".json", json);
            return json;
        }
        catch (Exception error)
        {
            string json = JsonConvert.SerializeObject(new { passed = false, startFrame, endFrame = Time.frameCount, checks,
                grade = actor.Grade, world = actor.WorldGrade, pending = actor.IsWorldPending, error = error.ToString() }, Formatting.Indented);
            File.WriteAllText(Folder + reportName + ".json", json);
            if (reportName == "baseline") return json;
            throw;
        }
        finally
        {
            actor.GradeChanged -= onGrade;
            actor.Body.gravityScale = gravity;
            input.SetOverride(false);
            progress.enabled = progressEnabled; tutorial.enabled = tutorialEnabled; story.enabled = storyEnabled;
        }
    }
}
