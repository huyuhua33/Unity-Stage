using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UniRx;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public static class VerifySharedWorld
{
    public static string Audit()
    {
        Require(!Application.isPlaying, "Audit saved scenes outside Play mode.");
        var rows = new List<string>();
        foreach (string name in new[] { "StageOne", "Day2", "Day3", "JumpPractice", "SkillSandbox" })
        {
            string path = "Assets/Scenes/" + name + ".unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool owned = !scene.isLoaded;
            if (owned) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                var actor = objects.SelectMany(g => g.GetComponents<CharacterAbilityController>()).Single();
                var hud = objects.SelectMany(g => g.GetComponents<CharacterStateHud>()).Single();
                Require(new SerializedObject(hud).FindProperty("character").objectReferenceValue == actor, name + " HUD target is wrong.");
                var states = objects.SelectMany(g => g.GetComponents<WorldStageObject>()).ToArray();
                foreach (var state in states)
                {
                    var level = state.GetComponentInParent<LevelWorldState>();
                    var explicitTarget = new SerializedObject(state).FindProperty("character").objectReferenceValue;
                    Require(explicitTarget == actor || (level != null && new SerializedObject(level).FindProperty("character").objectReferenceValue == actor), name + " has an unbound terrain observer.");
                    Require(Content(state).GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger).All(c => c is BoxCollider2D || c is CapsuleCollider2D), name + " has unsupported materializing collision.");
                }
                foreach (var go in objects)
                {
                    Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) == 0, "Missing script in " + name + ": " + go.name);
                    foreach (var component in go.GetComponents<Component>().Where(c => c != null))
                    {
                        var field = new SerializedObject(component).GetIterator();
                        while (field.Next(true))
                            if (field.propertyType == SerializedPropertyType.ObjectReference && field.objectReferenceValue == null && field.objectReferenceEntityIdValue != default)
                                throw new Exception("Missing reference in " + name + ": " + go.name + "." + field.propertyPath);
                    }
                }
                if (name == "StageOne" || name == "Day2")
                    Require(objects.All(PrefabUtility.IsPartOfPrefabInstance), name + " contains an unconnected GameObject.");
                rows.Add(name + ": one shared actor/status HUD, " + states.Length + " bound terrain observers; no missing scripts or references.");
            }
            finally { if (owned) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        }
        string result = "PASS\n" + string.Join("\n", rows);
        File.WriteAllText("verification/world-states/scene-audit.txt", result);
        return result;
    }

    public static string SaveCaptures()
    {
        const string folder = "Assets/verification/world-states";
        foreach (string file in Directory.GetFiles(folder, "*.png"))
            File.Copy(file, "verification/world-states/" + Path.GetFileName(file), true);
        AssetDatabase.DeleteAsset(folder);
        if (!Directory.EnumerateFileSystemEntries("Assets/verification").Any()) AssetDatabase.DeleteAsset("Assets/verification");
        return "Stored visual evidence outside Assets and removed temporary imported captures.";
    }

    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(12);
    }
    private static void Action(PlatformerInput input, string name) => ((IObserver<string>)input.ActionPressed).OnNext(name);
    private static bool Solid(Vector2 point)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        return Physics2D.OverlapBox(point, Vector2.one * 0.02f, 0f, filter, new Collider2D[8]) > 0;
    }
    private static GameObject[] Objects() => SceneManager.GetActiveScene().GetRootGameObjects()
        .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
    private static GameObject Content(WorldStageObject state) => (GameObject)new SerializedObject(state).FindProperty("content").objectReferenceValue;
    private static void Place(CharacterAbilityController actor, Vector2 position)
    {
        actor.Body.position = position;
        actor.Body.linearVelocity = Vector2.zero;
        actor.transform.position = new Vector3(position.x, position.y, actor.transform.position.z);
    }

    public static async Task<string> Runtime()
    {
        Require(Application.isPlaying, "Start a gameplay scene in Play mode.");
        string scene = SceneManager.GetActiveScene().name;
        var objects = Objects();
        var actor = objects.SelectMany(g => g.GetComponents<CharacterAbilityController>()).Single();
        var input = actor.GetComponent<PlatformerInput>();
        var playerInput = actor.GetComponent<PlayerInput>();
        var status = actor.GetComponent<DrunkStatusManager>();
        var hud = objects.SelectMany(g => g.GetComponents<CharacterStateHud>()).Single();
        var label = hud.GetComponentInChildren<UnityEngine.UI.Text>();
        var states = objects.SelectMany(g => g.GetComponents<WorldStageObject>()).ToArray();
        var checks = new List<string>();
        var errors = new List<string>();
        Application.LogCallback log = (text, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(text);
        };
        Application.logMessageReceived += log;
        Application.runInBackground = true;
        Time.maximumDeltaTime = 0.05f;
        playerInput.DeactivateInput();
        Vector2 spawn = actor.Motor.Position;
        string result;
        try
        {
            await Wait(0.3f);
            Require(actor.Grade == 0 && actor.WorldGrade == 0 && status.Target == actor, "Shared named character state did not start sober.");
            Require(states.All(s => s.Character == actor), "A terrain observer is not bound to its scene's shared actor.");
            Require(!actor.CanUseSkill("drunk-shadow", out _) && !actor.TryUseSkill("drunk-shadow"), "Sober actor can incorrectly use drunk shadow.");
            Require(label.text.Contains("清醒") && label.text.Contains("不可用"), "Shared HUD does not describe sober skill gating.");
            checks.Add($"Shared Runner/status/HUD authority starts sober; {states.Length} terrain observers bind to the same actor; sober shadow is unavailable.");

            var points = states.SelectMany(s => Content(s).GetComponentsInChildren<BoxCollider2D>(true))
                .Where(b => !b.isTrigger).Select(b => (Vector2)b.transform.TransformPoint(b.offset)).ToList();
            if (scene == "StageOne") points.Add(new Vector2(50f, 5.3f));
            if (scene == "Day2") { points.Add(new Vector2(44f, 0.95f)); points.Add(new Vector2(84f, 0.95f)); }
            var before = points.Select(Solid).ToArray();
            float drankAt = Time.time;
            Action(input, "Drink");
            Require(actor.Grade == 1 && actor.WorldGrade == 0 && actor.IsWorldPending && status.CurrentState == DrunkState.Drunk1,
                "Drink did not immediately update the actor independently of world terrain.");
            Require(actor.CanUseSkill("drunk-shadow", out _) && label.text.Contains("已解鎖"), "Drunk skill availability did not update immediately.");
            Action(input, "Shadow");
            Require(actor.ActiveSkillId == "drunk-shadow" && actor.Motor.HasMotionControl, "Drunk input did not execute the actual shared skill.");
            await Wait(0.08f);
            actor.InterruptSkill();
            Action(input, "Sober");
            Require(actor.Grade == 1, "Pending world change can be redirected before it settles.");
            while (Time.time - drankAt < 2.75f) await Task.Delay(12);
            Require(actor.WorldGrade == 0, "World switched before three seconds.");
            float until = Time.time + 5f;
            while ((actor.WorldGrade != 1 || actor.IsWorldPending) && Time.time < until) await Task.Delay(12);
            Require(actor.WorldGrade == 1 && !actor.IsWorldPending, "Drunk world did not settle after the shared delay.");
            var after = points.Select(Solid).ToArray();
            if (scene == "StageOne" || scene == "Day2" || scene == "Day3")
                Require(before.Where((solid, i) => solid != after[i]).Any(), "World swapped presentation but did not change physical terrain.");
            foreach (var state in states)
            {
                var data = new SerializedObject(state);
                bool desired = data.FindProperty("minimumGrade").intValue <= 1 && data.FindProperty("maximumGrade").intValue >= 1;
                Require(Content(state).activeSelf == desired, "A terrain variant is inconsistent with the committed drunk world: " + state.name);
            }
            checks.Add(states.Length > 0
                ? "Drink and Shadow use the shared input bus; character state/skill update immediately, terrain stays sober until three seconds, then authored visibility and physical collision change together."
                : "Drink and Shadow use the shared input bus; actor state and skills update immediately, and the shared world state follows after three seconds. This practice scene has no authored alternate terrain.");

            if (scene == "StageOne")
            {
                var cover = objects.Single(g => g.name == "Duct Cover (Closed)");
                Require(!cover.activeInHierarchy && !Solid(new Vector2(50f, 5.3f)), "Approved open duct artwork still has its closed blocker.");
                Place(actor, new Vector2(50f, 5.13f)); await Wait(0.25f);
                Require(actor.Motor.IsGrounded, "Open duct lost its permanent supporting floor.");
                Action(input, "Sober"); await Wait(3.25f);
                Require(actor.Grade == 0 && actor.WorldGrade == 0 && actor.IsWorldPending && !cover.activeSelf && actor.Motor.IsGrounded,
                    "Closed duct materialized through the actor or lost its floor.");
                Place(actor, spawn); await Wait(0.25f);
                Require(!actor.IsWorldPending && cover.activeSelf && Solid(new Vector2(50f, 5.3f)), "Duct did not close after the actor left.");
                checks.Add("Office uses the approved open/closed source art; sobering inside the duct defers its blocker, preserves support, and closes safely after leaving.");
            }
            else
            {
                Action(input, "Sober");
                Require(actor.Grade == 0 && actor.WorldGrade == 1 && !actor.CanUseSkill("drunk-shadow", out _), "Sobering did not immediately revoke drunk skill eligibility.");
                await Wait(3.25f);
                Require(actor.WorldGrade == 0 && !actor.IsWorldPending, "Sober world did not restore.");
            }
            Require(label.text.Contains("不可用"), "HUD did not restore sober skill state.");
            checks.Add("Sober input immediately removes drunk skill eligibility and restores the sober terrain through the same delayed authority.");

            for (int grade = 2; grade <= actor.MaximumGrade; grade++)
            {
                actor.Motor.Respawn(spawn); await Wait(0.25f);
                Require(status.TrySetState((DrunkState)grade), "Shared named-state API denied an authored allowed grade.");
                Require(actor.CanUseSkill("drunk-shadow", out _), "Allowed grade has no usable configured skill tier.");
                Action(input, "Shadow");
                Require(actor.ActiveSkillId == "drunk-shadow", "Allowed skill tier did not execute.");
                await Wait(0.08f);
                actor.Motor.Respawn(spawn); await Wait(0.25f);
                Require(actor.ActiveSkillId == null && !actor.Motor.HasMotionControl && actor.Grade == 0 && actor.WorldGrade == 0 && !actor.IsWorldPending,
                    "Respawn did not cancel skill, pending world and character state.");
                checks.Add($"Grade {grade} executes its configured skill tier; respawn cancels the skill and restores sober actor/world state.");
            }
            Require(errors.Count == 0, "Runtime errors: " + string.Join(";", errors));
            result = "PASS: " + scene + "\n" + string.Join("\n", checks) + "\nNo runtime errors.";
        }
        catch (Exception error) { result = "FAIL: " + scene + ": " + error + "\n" + string.Join("\n", checks); }
        finally
        {
            actor.Motor.Respawn(spawn);
            playerInput.ActivateInput();
            Application.logMessageReceived -= log;
        }
        File.WriteAllText("verification/world-states/" + scene + "-runtime.txt", result);
        return result;
    }
}
