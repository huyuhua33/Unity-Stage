using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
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

public static class VerifyPlayer
{
    private const string Report = "verification/project-organization/";
    private static readonly string[] Scenes = { "Day1", "Day2", "Day3", "JumpPractice", "SkillSandbox" };
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until) { if (watch.Elapsed.TotalSeconds > seconds + 8) throw new Exception("Player loop stopped advancing."); await Task.Delay(10); }
    }
    private static IEnumerable<CharacterAbilityController> Actors(Scene scene) => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CharacterAbilityController>(true));
    private static void Write(string path, object data) => File.WriteAllText(Report + path, JsonConvert.SerializeObject(data, Formatting.Indented));

    public static string Audit()
    {
        var messages = new List<string>();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animation/Runner.controller");
        var machine = controller.layers[0].stateMachine;
        var families = new[] { ("Idle", 3, .6f), ("Run", 8, 1.12f), ("Air", 8, 1.12f), ("Fall", 8, 1.12f),
            ("Drink", 7, .98f), ("Fart", 8, 1.04f / 1.5f), ("Electrocuted", 8, .88f), ("Glass Death", 8, 1.49f) };
        foreach (var family in families)
        {
            var state = machine.states.Single(s => s.state.name == family.Item1).state;
            var clip = (AnimationClip)state.motion;
            var keys = AnimationUtility.GetObjectReferenceCurve(clip, AnimationUtility.GetObjectReferenceCurveBindings(clip).Single());
            Require(keys.All(k => k.value != null && AssetDatabase.GetAssetPath(k.value).StartsWith("Assets/Art/Characters/Protagonist/")), "Wrong sprite source: " + state.name);
            Require(keys.Select(k => k.value).Distinct().Count() == family.Item2, "Wrong frame count: " + state.name);
            Require(Mathf.Abs(clip.length - family.Item3) < .015f, "Wrong animation timing: " + state.name);
            Require(machine.anyStateTransitions.Count(t => t.destinationState == state) == 1, "Missing or duplicated transition: " + state.name);
            messages.Add(state.name + ": " + family.Item2 + " source frames, " + clip.length.ToString("F2") + " seconds.");
        }
        Write("animation-audit.json", new { passed = true, messages });
        if (EditorApplication.isPlaying) return string.Join("\n", messages) + "\nAsset-only audit; preserved the user's active Play session.";
        var original = SceneManager.GetActiveScene();
        var settings = new List<object>();
        foreach (string name in Scenes)
        {
            string path = "Assets/Scenes/" + name + ".unity";
            Scene scene = SceneManager.GetSceneByPath(path); bool owned = !scene.isLoaded;
            if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var actor = Actors(scene).Single();
                Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(actor.gameObject) == "Assets/Prefabs/Runner.prefab", "Wrong player source in " + name);
                Require(actor.GetComponentsInChildren<Animator>(true).Length == 1 && actor.GetComponentsInChildren<SpriteRenderer>(true).Length == 1, "Duplicate player visual in " + name);
                Require(actor.GetComponentsInChildren<Rigidbody2D>(true).Length == 1 && actor.GetComponents<PlayerInput>().Length == 1, "Duplicate player control in " + name);
                var visual = actor.GetComponentInChildren<RunnerAnimator>(true);
                var so = new SerializedObject(visual);
                Require(so.FindProperty("character").objectReferenceValue == actor && so.FindProperty("motor").objectReferenceValue == actor.GetComponent<PlatformerMotor>(), "Broken internal references: " + name);
                Require(so.FindProperty("drink").objectReferenceValue != null && so.FindProperty("fart").objectReferenceValue != null, "Unbound action clips: " + name);
                Require(actor.GetComponent<DrunkStatusManager>().Target == actor && actor.GetComponent<CharacterHazardResponse>() != null, "Missing shared systems: " + name);
                var loadout = new SerializedObject(actor).FindProperty("initialLoadout").objectReferenceValue;
                string expected = name == "Day2" ? "Day2Loadout" : name == "Day3" ? "Day3Loadout" : name == "SkillSandbox" ? "WebPuzzleLoadout" : "RunnerLoadout";
                Require(loadout != null && loadout.name == expected, "Changed loadout in " + name + ": " + loadout);
                foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0, "Missing script: " + name + " " + t.name);
                settings.Add(new { scene = name, source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(actor.gameObject), loadout = loadout.name,
                    position = new[] { actor.transform.position.x, actor.transform.position.y }, gravity = actor.GetComponent<Rigidbody2D>().gravityScale,
                    sorting = visual.GetComponent<SpriteRenderer>().sortingOrder, components = actor.GetComponents<Component>().Select(c => c.GetType().Name).ToArray() });
                messages.Add(name + ": one shared Runner, original loadout, valid references, no missing scripts.");
            }
            finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
        }
        SceneManager.SetActiveScene(original);
        Require(!File.Exists("Assets/Prefabs/Abilities/RunnerAbilities.prefab") && !File.Exists("Assets/Prefabs/Day2/Characters/Runner Day2.prefab"), "Retired prefabs still present.");
        Write("audit.json", new { passed = true, messages, settings });
        return string.Join("\n", messages);
    }

    private static void State(Animator animator, string name)
    {
        Require(animator.GetCurrentAnimatorStateInfo(0).IsName(name), "Expected state " + name + "; got hash " + animator.GetCurrentAnimatorStateInfo(0).shortNameHash);
        var sprite = animator.GetComponent<SpriteRenderer>().sprite;
        Require(sprite != null && AssetDatabase.GetAssetPath(sprite).StartsWith("Assets/Art/Characters/Protagonist/"), "Animation is showing old artwork.");
    }

    public static async Task<string> PreviewDay2()
    {
        var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Day2.unity", new LoadSceneParameters(LoadSceneMode.Single));
        while (!load.isDone) await Task.Delay(10);
        await Wait(.3f);
        return "Day2 preview ready.";
    }

    public static string RestoreEditor()
    {
        Require(!EditorApplication.isPlaying, "Stop the test Play session first.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Day2.unity")
        {
            scene = SceneManager.GetSceneByPath("Assets/Scenes/Day2.unity");
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene("Assets/Scenes/Day2.unity", OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
        }
        Selection.activeGameObject = Actors(scene).Single().gameObject;
        string capture = "Assets/verification/project-organization/Day2-preview.png";
        if (File.Exists(capture))
        {
            File.Copy(capture, Report + "Day2-preview.png", true);
            // Only the native capture's newly created directory; contents were checked before cleanup.
            AssetDatabase.DeleteAsset("Assets/verification");
        }
        return "Day2 restored in Edit mode; shared Runner selected; preview saved outside Assets.";
    }

    public static async Task<string> Runtime()
    {
        Require(EditorApplication.isPlaying, "Enter Play mode first.");
        var messages = new List<string>();
        int frameStart = Time.frameCount;
        Scene original = SceneManager.GetActiveScene();
        Scene fixture = SceneManager.CreateScene("Player Animation Verification");
        SceneManager.SetActiveScene(fixture);
        var ground = new GameObject("Verification Floor"); ground.transform.position = new Vector3(0f, 198f, 0f);
        ground.AddComponent<BoxCollider2D>().size = new Vector2(100f, 1f);
        var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab"), new Vector3(0f, 199.25f, 0f), Quaternion.identity);
        try
        {
            var actor = player.GetComponent<CharacterAbilityController>();
            var motor = player.GetComponent<PlatformerMotor>();
            var input = player.GetComponent<PlatformerInput>();
            var animator = player.GetComponentInChildren<Animator>();
            var renderer = animator.GetComponent<SpriteRenderer>();
            player.GetComponent<PlayerInput>().DeactivateInput();
            await Wait(.35f); State(animator, "Idle"); Sprite first = renderer.sprite;
            await Wait(.25f); Require(renderer.sprite != first, "Idle sprite did not advance.");
            messages.Add("Idle advances through source sprites while grounded.");
            typeof(PlatformerInput).GetProperty("Direction").SetValue(input, Vector2.right);
            await Wait(.25f); State(animator, "Run"); first = renderer.sprite;
            await Wait(.16f); Require(renderer.sprite != first && motor.Velocity.x > 0f, "Run animation or real movement failed.");
            typeof(PlatformerInput).GetProperty("Direction").SetValue(input, Vector2.left);
            await Wait(.25f); Require(renderer.flipX && motor.Velocity.x < 0f, "Facing did not track movement.");
            typeof(PlatformerInput).GetProperty("Direction").SetValue(input, Vector2.zero);
            await Wait(.2f);
            ((IObserver<Unit>)input.JumpPressed).OnNext(Unit.Default);
            await Wait(.08f); State(animator, "Air"); Require(motor.Velocity.y > 0f, "Jump failed.");
            await Wait(.44f); State(animator, "Fall"); Require(motor.Velocity.y < 0f, "Fall failed.");
            await Wait(.5f); State(animator, "Idle");
            messages.Add("Actual movement, left-facing, jump ascent, fall and landing select the expected states.");
            Require(actor.HandleAction("Drink") && actor.Grade == 1, "Drink action denied.");
            await Wait(.1f); State(animator, "Drink"); first = renderer.sprite;
            await Wait(.2f); Require(renderer.sprite != first, "Drink sprites did not advance.");
            var response = player.GetComponent<CharacterHazardResponse>(); bool finished = false;
            Require(response.TryReact(CharacterHazardKind.Electricity, () => finished = true), "Electric reaction denied.");
            await Wait(.1f); State(animator, "Electrocuted");
            Require(!motor.enabled && !actor.Body.simulated && animator.GetInteger("Action") == 0 && !actor.HandleAction("Sober"), "Hazard failed to interrupt/lock action.");
            await Wait(.85f); Require(finished && motor.enabled && actor.Body.simulated, "Electric recovery failed.");
            actor.ResetRuntime(); await Wait(.08f); Require(animator.GetInteger("Action") == 0, "Reset played a spurious sober animation.");
            Require(actor.HandleAction("Drink") && actor.Grade == 1, "Second drink denied.");
            actor.Tick(3.1f);
            await Wait(1.05f);
            Require(actor.HandleAction("Sober") && actor.Grade == 0, "Sober action denied.");
            await Wait(.12f); State(animator, "Fart"); Require(motor.Velocity.y > 0f, "K did not play the fart and launch the player.");
            actor.Tick(3.1f);
            Require(actor.TrySetGrade(2), "Fart setup grade denied.");
            Require(actor.HandleAction("Sober") && actor.Grade == 1, "First airborne K fart denied.");
            await Wait(.12f); State(animator, "Fart"); first = renderer.sprite;
            Require(actor.HandleAction("Sober") && actor.Grade == 0 && motor.Velocity.y > 0f, "Second airborne K fart denied.");
            await Wait(.16f); Require(renderer.sprite != first, "Fart sprites did not advance.");
            Require(!actor.IsSkillEnabled("drunk-shadow") && !motor.HasMotionControl, "Day1 unexpectedly acquired shadow or retained movement control.");
            await Wait(.5f); Require(motor.IsGrounded, "Repeated fart did not land normally.");
            finished = false;
            Require(response.TryReact(CharacterHazardKind.BrokenGlass, () => { finished = true; motor.Respawn(new Vector2(0f, 199.25f)); }), "Glass reaction denied.");
            await Wait(.12f); State(animator, "Glass Death");
            await Wait(1.46f); Require(finished && !response.IsReacting && animator.GetInteger("Action") == 0 && animator.GetInteger("Hazard") == 0, "Glass respawn left a stale animation.");
            messages.Add("K spends grade and can repeat in the air during the world delay; hazards interrupt and recover cleanly.");
            Require(actor.HandleAction("Drink"), "Respawn drink denied.");
            await Wait(1.05f); State(animator, "Idle");
            messages.Add("One-shot drink completes and returns to locomotion automatically.");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            await SceneManager.UnloadSceneAsync(fixture);
        }
        foreach (string name in Scenes)
        {
            Scene scene = SceneManager.GetSceneByName(name); bool owned = !scene.isLoaded;
            if (owned) { var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + name + ".unity", new LoadSceneParameters(LoadSceneMode.Additive)); while (!load.isDone) await Task.Delay(10); scene = SceneManager.GetSceneByName(name); }
            try
            {
                var actor = Actors(scene).Single(); await Wait(.08f);
                Require(actor.isActiveAndEnabled && actor.Motor.isActiveAndEnabled, "Disabled scene player: " + name);
                Require(actor.MaximumGrade == (name == "Day2" ? 2 : name == "Day3" ? 1 : 3), "Wrong maximum grade: " + name);
                actor.ResetRuntime(); Require(actor.TrySetGrade(1), "Scene grade change denied: " + name);
                await Wait(.08f); State(actor.GetComponentInChildren<Animator>(), "Drink");
                string skillCue = null;
                Action<AbilityFxEvent> observeSkill = cue => skillCue = cue.Cue;
                actor.FxRequested += observeSkill;
                try
                {
                    if (name == "Day1" || name == "Day2" || name == "JumpPractice")
                    {
                        Require(!actor.IsSkillEnabled("drunk-shadow") && actor.HandleAction("Sober") && actor.Grade == 0 && skillCue == AbilityFxCues.Fart,
                            "Scene K did not spend grade and fart without granting shadow: " + name);
                        actor.ResetRuntime();
                        messages.Add(name + ": K spends grade and plays the shared fart; shadow is reserved for Day3.");
                        continue;
                    }
                    Require(actor.HandleAction("Shadow"), "Scene J skill denied: " + name);
                    actor.Tick(.02f);
                    Require(skillCue == AbilityFxCues.Fart && actor.Grade == 1 && actor.ActiveSkillId == "drunk-shadow",
                        "Scene J did not use the shared grade-one fart without spending grade: " + name);
                    await Wait(.04f); State(actor.GetComponentInChildren<Animator>(), "Fart");
                    var bodies = actor.GetComponent<Day3BodyController>();
                    Require(bodies == null || bodies.BodyCount == 0, "J unexpectedly left a body: " + name);
                }
                finally { actor.FxRequested -= observeSkill; }
                actor.ResetRuntime(); Require(actor.GetComponentInChildren<Animator>().GetInteger("Action") == 0, "Scene reset left an action: " + name);
                messages.Add(name + ": J uses the shared grade-one fart, preserves grade and leaves no body; animation, grade limit and reset work in Play mode.");
            }
            finally { if (owned) { var unload = SceneManager.UnloadSceneAsync(scene); while (!unload.isDone) await Task.Delay(10); } }
        }
        Require(Time.frameCount > frameStart + 30, "Insufficient advancing game frames.");
        Write("play-verification.json", new { passed = true, frameStart, frameEnd = Time.frameCount, messages });
        return string.Join("\n", messages);
    }
}
