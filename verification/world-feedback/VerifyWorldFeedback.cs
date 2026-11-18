using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class VerifyWorldFeedback
{
    private const string Folder = "verification/world-feedback/";
    private static readonly string[] Scenes = { "Day1", "Day2", "Day3", "JumpPractice", "SkillSandbox" };
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static T[] Find<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until)
        {
            if (watch.Elapsed.TotalSeconds > seconds + 8) throw new Exception("Unity frames stopped advancing.");
            await Task.Delay(10);
        }
    }
    private static Text Text(WorldStateFeedback feedback, string name) => feedback.GetComponentsInChildren<Text>(true).Single(t => t.name == name);
    private static Image Wash(WorldStateFeedback feedback) => feedback.GetComponentsInChildren<Image>(true).Single(i => i.name == "World Colour");
    private static async Task Capture(string name)
    {
        string path = Path.GetFullPath(Folder + name + ".png");
        ScreenCapture.CaptureScreenshot(path);
        await Wait(0.15f);
        Require(File.Exists(path), "Screenshot did not finish: " + name);
    }

    public static string Install()
    {
        Require(!EditorApplication.isPlaying, "Install outside Play mode.");
        Directory.CreateDirectory(Folder);
        const string before = "Assets/verification/world-feedback";
        if (Directory.Exists(before))
        {
            foreach (string file in Directory.GetFiles(before, "*.png")) File.Copy(file, Folder + Path.GetFileName(file), true);
            AssetDatabase.DeleteAsset(before); // This task's own temporary capture folder.
        }
        string path = OverMyDeadBody.Editor.SharedWorldInstaller.HudPrefab;
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            OverMyDeadBody.Editor.SharedWorldInstaller.ConfigureWorldFeedback(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/Day3.unity");
        bool owned = !scene.isLoaded;
        if (owned) scene = EditorSceneManager.OpenScene("Assets/Scenes/Day3.unity", OpenSceneMode.Additive);
        try
        {
            Require(!scene.isDirty, "Save Day3 before installing feedback.");
            var hud = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Day3Hud>(true)).Single();
            OverMyDeadBody.Editor.SharedWorldInstaller.ConfigureWorldFeedback(hud.gameObject, 90f);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
        AssetDatabase.SaveAssets();
        return "Updated shared HUD prefab and Day3's dedicated HUD; all five gameplay scenes have world feedback. No scene rebuild.";
    }

    public static async Task<string> Run()
    {
        Require(Application.isPlaying, "Start Day1 in Play mode first.");
        var report = new List<object>();
        var errors = new List<string>();
        Application.LogCallback captureLog = (message, stack, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += captureLog;
        int startFrame = Time.frameCount;
        try
        {
            foreach (string scene in Scenes)
            {
                {
                    var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + scene + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                    while (!load.isDone) await Task.Delay(10);
                }
                await Wait(0.35f);
                var actor = Find<CharacterAbilityController>().Single();
                var feedback = Find<WorldStateFeedback>().Single();
                var states = Find<WorldStageObject>();
                var input = actor.GetComponent<PlayerInput>();
                input.DeactivateInput();
                actor.Body.constraints = RigidbodyConstraints2D.FreezeAll;
                actor.Body.gravityScale = 0f;
                actor.Body.linearVelocity = Vector2.zero;
                actor.ResetRuntime();
                if (scene == "Day2")
                {
                    actor.Motor.Relocate(new Vector2(44f, 4.5f));
                    await Wait(0.6f); // Frame the authored rising-road section, rather than the unchanged entrance.
                }
                await Wait(0.1f);
                Require(Text(feedback, "State").text.Contains("清醒") && Wash(feedback).color.a == 0f, scene + ": initial sober presentation.");
                var original = states.Select(s => s.Content.activeSelf).ToArray();
                if (scene == "Day1" || scene == "Day2" || scene == "Day3") await Capture(scene + "-sober");
                Require(actor.TrySetGrade(1), scene + ": drink request denied.");
                await Wait(0.3f);
                Require(actor.WorldGrade == 0 && actor.IsWorldDelayPending, scene + ": world switched too early.");
                Require(Text(feedback, "Notice").text.Contains("即將改變"), scene + ": missing anticipation message.");
                if (scene == "Day2") await Capture(scene + "-pending");
                await Wait(2.3f);
                Require(actor.WorldGrade == 0, scene + ": world did not preserve three second delay.");
                await Wait(0.65f);
                Require(actor.WorldGrade == 1, scene + ": drunk world did not commit.");
                Require(Text(feedback, "State").text.Contains("微醺") && Wash(feedback).color.a > 0.06f, scene + ": missing committed world colour/badge.");
                int changed = states.Where((s, i) => s.Content.activeSelf != original[i]).Count();
                if (scene == "Day2" || scene == "Day3" || scene == "SkillSandbox") Require(changed > 0, scene + ": authored terrain did not change.");
                int contours = Find<LineRenderer>().Count(l => l.name == "Terrain Edge");
                if (scene == "Day2") Require(contours > 0, "Day2: no local terrain contours.");
                if (scene == "Day1" || scene == "Day2" || scene == "Day3") await Capture(scene + "-drunk");
                Require(actor.TrySetGrade(0), scene + ": sober request denied.");
                await Wait(3.3f);
                Require(actor.WorldGrade == 0 && !actor.IsWorldPending, scene + ": sober terrain did not restore.");
                await Wait(1.8f);
                Require(Wash(feedback).color.a == 0f && !Text(feedback, "Notice").gameObject.activeInHierarchy, scene + ": transition did not settle.");

                // Reset during anticipation must cancel cues alongside the actual queued state.
                actor.TrySetGrade(1);
                await Wait(0.15f);
                actor.ResetRuntime();
                await Wait(0.1f);
                Require(!actor.IsWorldPending && actor.WorldGrade == 0 && Wash(feedback).color.a == 0f, scene + ": reset left stale feedback.");
                feedback.enabled = false;
                await Wait(0.05f);
                Require(!feedback.transform.Find("World Change Feedback").gameObject.activeSelf, scene + ": disabled feedback still draws.");
                feedback.enabled = true;
                await Wait(0.1f);
                Require(feedback.transform.Find("World Change Feedback").gameObject.activeSelf, scene + ": feedback failed to rebind after enable.");
                if (scene == "SkillSandbox")
                {
                    var settings = new SerializedObject(feedback);
                    settings.FindProperty("reducedMotion").boolValue = true;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    actor.TrySetGrade(1);
                    await Wait(3.25f);
                    Require(Mathf.Abs(Wash(feedback).color.a - 0.065f) < 0.001f, "Reduced motion still adds a screen pulse.");
                    Require(Find<LineRenderer>().Where(l => l.name == "Terrain Edge").All(l => Mathf.Abs(l.widthMultiplier - 0.035f) < 0.001f), "Reduced motion still expands terrain contours.");
                    settings.Update();
                    settings.FindProperty("intensity").floatValue = 0f;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    await Wait(0.1f);
                    Require(!feedback.transform.Find("World Change Feedback").gameObject.activeSelf && !Find<LineRenderer>().Any(l => l.name == "Terrain Edge" && l.gameObject.activeInHierarchy), "Zero intensity leaves feedback visible.");
                    Require(actor.WorldGrade == 1, "Disabling visuals changed world state.");
                    settings.Update();
                    settings.FindProperty("intensity").floatValue = 1f;
                    settings.FindProperty("reducedMotion").boolValue = false;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    actor.ResetRuntime();
                    await Wait(0.1f);
                }
                report.Add(new { scene, observerCount = states.Length, changed, contours, passed = true, checks = "pending; 3s delay; committed colour/badge; terrain toggles; sober restoration; reset; disable/enable" });
            }

            // Isolated collision probe proves feedback follows the actual safe materialisation.
            await VerifyDeferred();
            report.Add(new { scene = "isolated deferred terrain", passed = true });
            // Day3 may queue a drunk world while the actor is already sober again.
            await VerifyDay3Queue();
            report.Add(new { scene = "Day3 queued transitions", passed = true });
            Require(errors.Count == 0, string.Join("\n", errors));
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = true, startFrame, endFrame = Time.frameCount, report, errors }, Formatting.Indented));
            return JsonConvert.SerializeObject(new { passed = true, scenes = report, startFrame, endFrame = Time.frameCount });
        }
        catch (Exception e)
        {
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, error = e.ToString(), report, errors }, Formatting.Indented));
            throw;
        }
        finally { Application.logMessageReceived -= captureLog; }
    }

    private static async Task VerifyDeferred()
    {
        var actor = Find<CharacterAbilityController>().Single();
        var feedback = Find<WorldStateFeedback>().Single();
        var holder = new GameObject("Feedback verification terrain");
        var content = new GameObject("Content");
        content.transform.SetParent(holder.transform);
        content.transform.position = actor.transform.position;
        var solid = content.AddComponent<BoxCollider2D>();
        solid.size = new Vector2(2f, 3f);
        content.SetActive(false);
        // Configure before enabling so Awake reads authored fields.
        holder.SetActive(false);
        var source = holder.AddComponent<WorldStageObject>();
        var data = new SerializedObject(source);
        data.FindProperty("content").objectReferenceValue = content;
        data.ApplyModifiedPropertiesWithoutUndo();
        holder.SetActive(true);
        source.BindTarget(actor);
        feedback.BindTarget(actor);
        actor.Body.simulated = true;
        actor.Body.gravityScale = 0f;
        Physics2D.SyncTransforms();
        actor.TrySetGrade(1);
        await Wait(3.25f);
        Require(actor.WorldGrade == 1 && source.IsDeferred && !content.activeSelf && actor.IsWorldPending && !actor.IsWorldDelayPending, "Unsafe terrain was not deferred.");
        Require(Text(feedback, "Notice").text.Contains("安全出現"), "Deferred terrain lacks a truthful safety message.");
        actor.Motor.Relocate(actor.Motor.Position + Vector2.up * 5f);
        Physics2D.SyncTransforms();
        await Wait(0.15f);
        Require(content.activeSelf && !source.IsDeferred && !actor.IsWorldPending, "Terrain did not appear safely after the actor left.");
        Object.Destroy(holder);
        actor.ResetRuntime();
        await Wait(0.1f);
    }

    private static async Task VerifyDay3Queue()
    {
        var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Day3.unity", new LoadSceneParameters(LoadSceneMode.Single));
        while (!load.isDone) await Task.Delay(10);
        await Wait(0.3f);
        var actor = Find<CharacterAbilityController>().Single();
        var feedback = Find<WorldStateFeedback>().Single();
        actor.GetComponent<PlayerInput>().DeactivateInput();
        actor.Body.constraints = RigidbodyConstraints2D.FreezeAll;
        actor.Body.gravityScale = 0f;
        actor.Body.linearVelocity = Vector2.zero;
        actor.TrySetGrade(1);
        await Wait(0.7f);
        actor.TrySetGrade(0);
        await Wait(2.55f);
        Require(actor.Grade == 0 && actor.WorldGrade == 1 && actor.IsWorldDelayPending, "Day3 independent queue was changed.");
        Require(Text(feedback, "State").text.Contains("微醺") && Text(feedback, "Notice").text.Contains("即將改變"), "Feedback confuses actor grade with queued world grade.");
        await Wait(0.8f);
        Require(actor.WorldGrade == 0 && !actor.IsWorldPending, "Day3 second queued transition did not restore.");
    }

    public static async Task<string> VisibleDay3Terrain()
    {
        Require(Application.isPlaying && SceneManager.GetActiveScene().name == "Day3", "Run in Day3 Play mode.");
        var actor = Find<CharacterAbilityController>().Single();
        var candidate = Find<WorldStageObject>().First(s => !s.IsVisibleAtGrade(0) && s.Content.GetComponentsInChildren<BoxCollider2D>(true).Any(b => !b.isTrigger));
        var room = candidate.GetComponentInParent<Day3Room>();
        actor.GetComponent<Day3Route>().EnterRoom(room.id);
        await Wait(0.6f);
        actor.Body.constraints = RigidbodyConstraints2D.FreezeAll;
        actor.Body.gravityScale = 0f;
        actor.GetComponent<PlayerInput>().DeactivateInput();
        await Capture("Day3-" + room.id + "-sober");
        Require(actor.TrySetGrade(1), "Day3 visible terrain drink denied.");
        await Wait(3.3f);
        int contours = room.GetComponentsInChildren<LineRenderer>(true).Count(l => l.name == "Terrain Edge" && l.gameObject.activeInHierarchy);
        Require(contours > 0, "No contours in a Day3 room containing altered terrain.");
        await Capture("Day3-" + room.id + "-drunk");
        string result = JsonConvert.SerializeObject(new { passed = true, room = room.id, contours, camera = Camera.main.transform.position.ToString() });
        File.WriteAllText(Folder + "day3-visible-terrain.json", result);
        return result;
    }

    public static string Audit()
    {
        Require(!Application.isPlaying, "Audit outside Play mode.");
        var report = new List<object>();
        foreach (string name in Scenes)
        {
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/" + name + ".unity");
            bool owned = !scene.isLoaded;
            if (owned) scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var feedback = roots.SelectMany(r => r.GetComponentsInChildren<WorldStateFeedback>(true)).Single();
                var data = new SerializedObject(feedback);
                Require(data.FindProperty("font").objectReferenceValue != null && data.FindProperty("outlineMaterial").objectReferenceValue != null, name + ": missing feedback assets.");
                Require(roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0), name + ": missing script.");
                Require(!scene.isDirty, name + ": audit dirtied the scene.");
                report.Add(new { scene = name, passed = true, feedbackCount = 1 });
            }
            finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
        }
        if (Directory.Exists("Assets/verification") && !Directory.EnumerateFileSystemEntries("Assets/verification").Any()) AssetDatabase.DeleteAsset("Assets/verification");
        string result = JsonConvert.SerializeObject(new { passed = true, scenes = report }, Formatting.Indented);
        File.WriteAllText(Folder + "scene-audit.json", result);
        return result;
    }
}
