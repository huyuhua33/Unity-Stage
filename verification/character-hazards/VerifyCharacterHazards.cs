using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UniRx;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyCharacterHazards
{
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static T Read<T>(Object target, string property) where T : Object => (T)new SerializedObject(target).FindProperty(property).objectReferenceValue;
    private static GameObject[] Objects(Scene scene) => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
    private static async Task Wait(float seconds) { float end = Time.time + seconds; while (Time.time < end) await Task.Delay(10); }
    private static void Press(IObservable<Unit> stream) => ((IObserver<Unit>)stream).OnNext(Unit.Default);
    private static void Place(PlatformerMotor motor, Vector2 point)
    {
        var body = motor.GetComponent<Rigidbody2D>();
        body.position = point;
        body.linearVelocity = Vector2.zero;
        motor.transform.position = new Vector3(point.x, point.y, motor.transform.position.z);
        Physics2D.SyncTransforms();
    }

    public static string Audit()
    {
        Require(!EditorApplication.isPlaying, "Stop Play mode first.");
        Scene original = SceneManager.GetActiveScene();
        var lines = new List<string>();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animation/Runner.controller");
        var machine = controller.layers[0].stateMachine;
        Require(controller.parameters.Count(p => p.name == "Hazard" && p.type == AnimatorControllerParameterType.Int) == 1, "Missing or duplicate Hazard parameter.");
        foreach (var pair in new[] { ("Electrocuted", .88f), ("Glass Death", 1.49f) })
        {
            var state = machine.states.Single(s => s.state.name == pair.Item1).state;
            var clip = (AnimationClip)state.motion;
            var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
            var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
            Require(keys.Select(k => k.value).Distinct().Count() == 8, "Missing source frames: " + state.name);
            Require(Mathf.Abs(clip.length - pair.Item2) < .015f && !AnimationUtility.GetAnimationClipSettings(clip).loopTime, "Incorrect reference timing or looping: " + state.name);
            lines.Add($"{state.name}: 8 source frames, {clip.length:F2}s, non-looping, source GIF final hold preserved.");
        }
        foreach (string name in new[] { "StageOne", "Day2", "Day3", "JumpPractice", "SkillSandbox" })
        {
            string path = "Assets/Scenes/" + name + ".unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool owned = !scene.isLoaded;
            if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var objects = Objects(scene);
                var actor = objects.SelectMany(o => o.GetComponents<CharacterAbilityController>()).Single();
                var response = actor.GetComponent<CharacterHazardResponse>();
                Require(response != null && Read<RunnerAnimator>(response, "visual") != null && Read<AnimationClip>(response, "electrocute") != null && Read<AnimationClip>(response, "glassDeath") != null,
                    "Missing shared response or references: " + name);
                Require(PrefabUtility.IsPartOfPrefabInstance(response), "Response is not inherited from the Runner Prefab: " + name);
                int electric = 0, glass = 0;
                foreach (var zone in objects.SelectMany(o => o.GetComponents<LevelTrigger>()))
                {
                    int kind = new SerializedObject(zone).FindProperty("hazard").intValue;
                    bool isElectric = zone.GetComponent<Day2ElectricHazard>() != null;
                    bool isGlass = zone.name.StartsWith("Broken Glass") || zone.transform.parent?.name == "Broken Glass";
                    if (isElectric) { electric++; Require(kind == 1, "Electric hazard has incorrect reaction: " + zone.name); }
                    else if (isGlass) { glass++; Require(kind == 2, "Glass has incorrect reaction: " + zone.name); }
                    else Require(kind == 0, "An unrelated obstacle was assigned a glass/electric reaction: " + zone.name);
                }
                foreach (var go in objects)
                {
                    Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) == 0, "Missing script: " + go.name);
                    foreach (var component in go.GetComponents<Component>().Where(c => c != null))
                    {
                        var property = new SerializedObject(component).GetIterator();
                        while (property.Next(true)) if (property.propertyType == SerializedPropertyType.ObjectReference)
                            Require(property.objectReferenceValue != null || property.objectReferenceEntityIdValue == UnityEngine.EntityId.None, "Missing reference: " + go.name + "/" + property.propertyPath);
                    }
                }
                lines.Add($"{name}: one connected shared character response, {electric} electrical and {glass} broken-glass zones; no missing scripts/references.");
            }
            finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
        }
        string result = "PASS\n" + string.Join("\n", lines);
        if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
        File.WriteAllText("verification/character-hazards/scene-audit.txt", result);
        return result;
    }

    public static async Task<string> Runtime()
    {
        Require(Application.isPlaying, "Start a fresh StageOne, Day2 or Day3 Play session.");
        var scene = SceneManager.GetActiveScene();
        var objects = Objects(scene);
        var actor = objects.SelectMany(o => o.GetComponents<CharacterAbilityController>()).Single();
        var motor = actor.Motor;
        var body = actor.Body;
        var input = motor.GetComponent<PlatformerInput>();
        var playerInput = motor.GetComponent<PlayerInput>();
        var progress = motor.GetComponent<LevelProgressController>();
        var response = motor.GetComponent<CharacterHazardResponse>();
        var animator = motor.GetComponentInChildren<Animator>();
        var sprite = animator.GetComponent<SpriteRenderer>();
        var hud = objects.SelectMany(o => o.GetComponents<CharacterStateHud>()).Single().GetComponentInChildren<UnityEngine.UI.Text>();
        var expected = scene.name == "Day2" ? CharacterHazardKind.Electricity : CharacterHazardKind.BrokenGlass;
        var zone = objects.SelectMany(o => o.GetComponents<LevelTrigger>()).First(z => z.isActiveAndEnabled &&
            new SerializedObject(z).FindProperty("hazard").intValue == (int)expected);
        Vector2 spawn = motor.Position;
        var checks = new List<string>();
        var errors = new List<string>();
        Application.LogCallback log = (text, stack, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(text); };
        Application.logMessageReceived += log;
        Application.runInBackground = true;
        Time.maximumDeltaTime = .05f;
        playerInput.DeactivateInput();
        int respawns = 0;
        Action count = () => respawns++;
        motor.Respawned += count;
        string result;
        try
        {
            await Wait(.3f);
            Require(!response.IsReacting && motor.enabled && body.simulated, "Character does not start in normal control.");
            var checkpoint = objects.SelectMany(o => o.GetComponents<LevelTrigger>()).FirstOrDefault(z => z.isActiveAndEnabled &&
                new SerializedObject(z).FindProperty("kind").intValue == 1 && Read<Transform>(z, "spawn") != null);
            Vector2 checkpointPosition = spawn;
            if (checkpoint != null)
            {
                checkpointPosition = Read<Transform>(checkpoint, "spawn").position;
                var trigger = checkpoint.GetComponent<BoxCollider2D>();
                Place(motor, trigger.transform.TransformPoint(trigger.offset));
                await Wait(.2f);
            }
            var electric = zone.GetComponent<Day2ElectricHazard>();
            if (electric != null)
            {
                float until = Time.time + 6f;
                while (!electric.IsPowered && Time.time < until) await Task.Delay(10);
                Require(electric.IsPowered, "Electrical obstacle never powered on.");
            }
            Require(actor.TrySetGrade(1) && actor.TryUseSkill("drunk-shadow"), "Cannot start a real drunk skill before contact.");
            var hitbox = zone.GetComponent<BoxCollider2D>();
            Vector2 contact = hitbox.transform.TransformPoint(hitbox.offset);
            if (expected == CharacterHazardKind.BrokenGlass)
            {
                // Touch with the feet, as during play; placing the body at floor height can
                // let static-ground separation eject it before the trigger is evaluated.
                float shapeOffset = actor.Shape.bounds.center.y - body.position.y;
                contact.y = hitbox.bounds.max.y + actor.Shape.bounds.extents.y - shapeOffset - .10f;
            }
            Place(motor, contact);
            float startedAt = Time.time;
            float timeout = Time.time + 1f;
            while (!response.IsReacting && Time.time < timeout) await Task.Delay(8);
            Require(response.CurrentState == expected, "Real obstacle contact did not select its specific character state.");
            Require(actor.ActiveSkillId == null && !motor.HasMotionControl && !motor.enabled && !body.simulated, "Hit did not interrupt skill and freeze control/simulation.");
            Require(!actor.TryUseSkill("drunk-shadow") && !actor.HandleAction("Drink") && !actor.TrySetGrade(0), "Dead character can still use skills or change drunkenness.");
            checks.Add("Real Collider2D contact selects the correct reaction and interrupts the active skill; movement, drinking and skill input are blocked.");
            Vector2 locked = body.position;
            float duration = Read<AnimationClip>(response, expected == CharacterHazardKind.Electricity ? "electrocute" : "glassDeath").length;
            var frames = new HashSet<string>();
            bool captured = false;
            progress.ReceiveHazard(CharacterHazardKind.Generic);
            progress.ReceiveHazard(expected);
            progress.Complete();
            while (response.IsReacting)
            {
                frames.Add(sprite.sprite.name);
                Require(respawns == 0 && Vector2.Distance(body.position, locked) < .001f, "Reaction was skipped or character drifted.");
                if (Time.time - startedAt > .2f)
                {
                    string label = expected == CharacterHazardKind.Electricity ? "觸電" : "碎玻璃";
                    Require(hud.text.Contains(label) && hud.text.Contains("受傷中不可用"), "HUD does not show the specific injury state.");
                    string stateName = expected == CharacterHazardKind.Electricity ? "Electrocuted" : "Glass Death";
                    Require(animator.GetCurrentAnimatorStateInfo(0).IsName(stateName), "Locomotion has overwritten the injury animation.");
                }
                if (!captured && Time.time - startedAt > (expected == CharacterHazardKind.Electricity ? .40f : .32f))
                {
                    ScreenCapture.CaptureScreenshot("verification/character-hazards/" + scene.name + "-reaction.png");
                    captured = true;
                }
                Require(Time.time - startedAt < duration + 1f, "Reaction never finished.");
                await Task.Delay(8);
            }
            Require(Time.time - startedAt >= duration - .06f && respawns == 1, "Animation did not finish once before respawning.");
            await Wait(.25f);
            Require(frames.Count(n => n.StartsWith(expected == CharacterHazardKind.Electricity ? "electrocute_" : "step_death_")) == 8, "Not all eight authored frames appeared: " + string.Join(",", frames));
            Require(motor.enabled && body.simulated && actor.Grade == 0 && actor.WorldGrade == 0 && !actor.IsWorldPending && !motor.HasMotionControl,
                "Checkpoint respawn did not restore normal control and sober actor/world state.");
            Require(Mathf.Abs(motor.Position.x - checkpointPosition.x) < .15f, "Death did not restore the most recently touched checkpoint.");
            Require(animator.GetInteger("Hazard") == 0 && !hud.text.Contains("受傷中"), "Injury presentation did not clear.");
            checks.Add($"All 8 native Animator frames played for {duration:F2}s, including the final pose; duplicate/generic hits and exit contact cannot bypass the sequence.");
            checks.Add("One checkpoint respawn restores movement, physics, normal animation, sober character/world state and HUD.");

            int previous = respawns;
            progress.ReceiveHazard(expected);
            await Wait(.15f);
            Require(response.IsReacting, "Cannot start a second reaction.");
            Press(input.RestartPressed);
            Require(!response.IsReacting && motor.enabled && body.simulated && respawns == previous + 1, "R did not immediately cancel the reaction.");
            await Wait(duration + .2f);
            Require(respawns == previous + 1 && !response.IsReacting, "Cancelled coroutine respawned the player again later.");
            checks.Add("R cancels a live reaction immediately; no stale delayed respawn follows.");

            progress.ReceiveHazard(expected); await Wait(.1f);
            response.enabled = false;
            Require(motor.enabled && body.simulated && !response.IsReacting, "Disabling the reaction left the character frozen.");
            response.enabled = true;
            motor.Respawn(spawn); await Wait(.2f);
            Require(errors.Count == 0, "Runtime errors: " + string.Join(";", errors));
            checks.Add("Disable/re-enable cleans up the sequence and restores the body; zero runtime errors.");
            result = "PASS: " + scene.name + "\n" + string.Join("\n", checks);
        }
        catch (Exception error) { result = "FAIL: " + scene.name + ": " + error + "\n" + string.Join("\n", checks); }
        finally
        {
            response.CancelReaction();
            motor.Respawned -= count;
            motor.Respawn(spawn);
            playerInput.ActivateInput();
            Application.logMessageReceived -= log;
        }
        File.WriteAllText("verification/character-hazards/" + scene.name + "-runtime.txt", result);
        return result;
    }
}
