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
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyFartAvailability
{
    private const string Folder = "verification/skill-availability/";
    private static readonly string[] Loadouts = { "Assets/Settings/CharacterAbilities/RunnerLoadout.asset", "Assets/Settings/Day2/Day2Loadout.asset" };
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
    public static string Configure()
    {
        foreach (string path in Loadouts)
        {
            var loadout = Load<CharacterLoadout>(path);
            var data = new SerializedObject(loadout);
            data.FindProperty("skills").arraySize = 0;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(loadout);
            foreach (var actor in Object.FindObjectsByType<CharacterAbilityController>())
                if (new SerializedObject(actor).FindProperty("initialLoadout").objectReferenceValue == loadout)
                    actor.RevokeSkill("drunk-shadow");
        }
        // The sandbox skill's authoring policy is independent of D1/D2's bottle-powered K.
        var shadow = Load<SequenceSkillDefinition>("Assets/Settings/CharacterAbilities/DrunkShadow.asset");
        var shadowData = new SerializedObject(shadow);
        shadowData.FindProperty("oncePerAirborne").boolValue = true;
        shadowData.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(shadow);
        var day3 = Load<CharacterLoadout>("Assets/Settings/Day3/Day3Loadout.asset");
        Require(day3.Skills.Any(s => s.InputAction == "Shadow"), "D3 shadow configuration missing.");
        return "D1/D2 use K only; D3 retains its existing shadow skill.";
    }
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until)
        {
            Require(watch.Elapsed.TotalSeconds < seconds + 10f, "Player loop stopped.");
            await Task.Delay(10);
        }
    }
    private static void Fresh(CharacterAbilityController actor, int grade)
    {
        actor.GetComponent<CharacterHazardResponse>().CancelReaction();
        actor.ResetRuntime();
        actor.Motor.Relocate(new Vector2(1000f, 1000f));
        actor.Body.gravityScale = 0f;
        actor.Body.linearVelocity = new Vector2(0f, -2f);
        Require(!actor.Motor.IsGrounded && actor.TrySetGrade(grade), "Could not prepare airborne grade.");
    }
    public static async Task<string> Run()
    {
        Require(Application.isPlaying, "Run in Play Mode.");
        Scene original = SceneManager.GetActiveScene();
        Scene fixture = SceneManager.CreateScene("K Fart Availability Verification");
        SceneManager.SetActiveScene(fixture);
        int startFrame = Time.frameCount;
        float worldDelay = new SerializedObject(Load<DelayedWorldMechanicDefinition>("Assets/Settings/CharacterAbilities/DelayedWorld.asset"))
            .FindProperty("delaySeconds").floatValue;
        var reports = new List<object>();
        var errors = new List<string>();
        Application.LogCallback capture = (message, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += capture;
        try
        {
            foreach (string path in Loadouts)
            {
                var loadout = Load<CharacterLoadout>(path);
                Require(!loadout.Skills.Any(s => s.InputAction == "Shadow"), "D1/D2 must not grant shadow.");
                var player = Object.Instantiate(Load<GameObject>("Assets/Prefabs/Runner.prefab"), new Vector3(1000f, 1000f), Quaternion.identity);
                var actor = player.GetComponent<CharacterAbilityController>();
                player.GetComponent<PlayerInput>().DeactivateInput();
                actor.ApplyLoadout(loadout);
                await Wait(0.05f);
                int cues = 0;
                actor.FxRequested += cue => { if (cue.Cue == AbilityFxCues.Fart) cues++; };
                Fresh(actor, 2);
                Require(actor.IsWorldDelayPending && actor.WorldGrade == 0, "World must still be sober.");
                int before = cues;
                Require(actor.HandleAction("Sober") && actor.Grade == 1 && actor.Body.linearVelocity.y >= 8.75f, "K blocked during transition/in the air.");
                var animator = player.GetComponentInChildren<Animator>();
                animator.Update(0f);
                animator.Update(0.15f);
                Require(actor.HandleAction("Sober") && actor.Grade == 0 && actor.Body.linearVelocity.y >= 8.75f && cues == before + 2, "Second airborne K failed.");
                animator.Update(0f);
                Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Fart") && animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.02f, "Repeated K did not restart its animation.");
                Vector2 velocity = actor.Body.linearVelocity;
                actor.HandleAction("Sober");
                Require(cues == before + 2 && actor.Body.linearVelocity == velocity, "Empty K emitted another fart.");
                Require(!actor.HandleAction("Shadow"), "D1/D2 unexpectedly allowed shadow.");

                Fresh(actor, 2);
                actor.Tick(3.01f);
                Require(actor.WorldGrade == 2, "Initial world did not settle.");
                actor.HandleAction("Sober");
                Require(actor.TrySetGrade(2) && actor.Grade == 2 && actor.WorldGrade == 2 && actor.IsWorldDelayPending,
                    "Pending world blocked immediate drinking.");
                actor.Tick(1f);
                actor.HandleAction("Sober");
                actor.Tick(0.5f);
                actor.HandleAction("Sober");
                actor.Tick(worldDelay - 0.1f);
                Require(actor.WorldGrade == 2 && actor.IsWorldDelayPending, "World committed a stale intermediate grade.");
                actor.Tick(0.11f);
                Require(actor.WorldGrade == 0 && !actor.IsWorldPending, "World did not follow the latest grade after the configured delay.");

                Fresh(actor, 1);
                var holder = new GameObject("Deferred test solid"); holder.SetActive(false);
                var content = new GameObject("Content"); content.transform.SetParent(holder.transform);
                content.transform.position = actor.Body.position;
                content.AddComponent<BoxCollider2D>().size = new Vector2(2f, 3f); content.SetActive(false);
                var observer = holder.AddComponent<WorldStageObject>();
                var data = new SerializedObject(observer);
                data.FindProperty("content").objectReferenceValue = content; data.ApplyModifiedPropertiesWithoutUndo();
                holder.SetActive(true); observer.BindTarget(actor); Physics2D.SyncTransforms();
                actor.Tick(3.01f);
                Require(observer.IsDeferred && actor.IsWorldPending && !content.activeSelf, "Solid did not defer around the actor.");
                Require(actor.HandleAction("Sober") && actor.Grade == 0 && !content.activeSelf, "Deferred terrain blocked K or materialized through the actor.");
                actor.Tick(3.01f);
                Require(!observer.IsDeferred && !content.activeSelf && !actor.IsWorldPending, "Sober world left stale terrain pending.");
                holder.SetActive(false); Object.Destroy(holder);

                Fresh(actor, 1);
                var response = player.GetComponent<CharacterHazardResponse>();
                Require(response.TryReact(CharacterHazardKind.Electricity, () => { }), "Could not prepare injury.");
                Require(!actor.HandleAction("Sober"), "Injury allowed K.");
                response.CancelReaction(); actor.ResetRuntime();
                Require(actor.Grade == 0 && actor.WorldGrade == 0 && !actor.IsWorldPending && !actor.Motor.HasMotionControl, "Reset left stale state.");
                reports.Add(new { loadout = loadout.name, pendingK = true, airborneRepeatK = true, emptyKDenied = true, animationRestart = true, deferredTerrainSafe = true, injuryAndReset = true, noShadow = true, passed = true });
                Object.Destroy(player); await Wait(0.05f);
            }
            Require(errors.Count == 0, string.Join("\n", errors));
            string json = JsonConvert.SerializeObject(new { passed = true, startFrame, endFrame = Time.frameCount, reports, errors }, Formatting.Indented);
            File.WriteAllText(Folder + "play-verification.json", json); return json;
        }
        catch (Exception error)
        {
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, error = error.ToString(), reports, errors }, Formatting.Indented)); throw;
        }
        finally
        {
            Application.logMessageReceived -= capture; SceneManager.SetActiveScene(original);
            var unload = SceneManager.UnloadSceneAsync(fixture); while (!unload.isDone) await Task.Delay(10);
        }
    }
}
