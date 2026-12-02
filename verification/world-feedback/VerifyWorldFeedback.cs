using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using OverMyDeadBody.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class VerifyWorldFeedback
{
    private static readonly string[] Scenes = { "Day1", "Day2", "Day3", "Day4", "JumpPractice", "SkillSandbox" };
    private static readonly Color Sober = new(0.32f, 0.91f, 1f);
    private static readonly Color Drunk = new(0.94f, 0.38f, 1f);
    private static readonly Color Waiting = new(1f, 0.77f, 0.28f);

    public static string Install() => SharedWorldInstaller.Install();

    public static string Audit()
    {
        Require(!Application.isPlaying, "Run the HUD audit in Edit Mode.");
        foreach (string name in Scenes)
        {
            string path = $"Assets/Scenes/{name}.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var hud = Find<GameplayHud>(scene).Single();
                var actor = Find<CharacterAbilityController>(scene).Single();
                var target = new SerializedObject(hud).FindProperty("character").objectReferenceValue;
                Require(target == null || target == actor, name + ": HUD actor override binds to a different actor.");
                Require(hud.gameObject.activeInHierarchy, name + ": shared HUD must be active.");
                Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hud) == SharedWorldInstaller.HudPrefab,
                    name + ": HUD is not an instance of the shared prefab.");
                var feedback = hud.GetComponent<WorldStateFeedback>();
                var worldFrame = hud.GetComponentInChildren<WorldStateFrame>(true);
                var meter = hud.GetComponentInChildren<DrunkMeter>(true);
                Require(feedback != null && worldFrame != null && meter != null, name + ": shared HUD widget is missing.");
                bool showWorldHud = name != "Day1";
                Require(feedback.enabled == showWorldHud && worldFrame.gameObject.activeSelf == showWorldHud &&
                    meter.gameObject.activeSelf == showWorldHud, name + ": unexpected world HUD visibility.");
                var screen = ReadDrunkScreen(hud);
                Require(screen.Frame.sprite != null && screen.Dimmer.color == new Color(0f, 0f, 0f, 0.12f) &&
                    !screen.Frame.raycastTarget && !screen.Dimmer.raycastTarget, name + ": incorrect drunk screen graphics.");
                Require(screen.Dimmer.transform.GetSiblingIndex() < screen.Frame.transform.GetSiblingIndex() &&
                    screen.Frame.transform.GetSiblingIndex() < worldFrame.transform.GetSiblingIndex() &&
                    screen.Frame.transform.GetSiblingIndex() < meter.transform.GetSiblingIndex(),
                    name + ": drunk screen effect must appear below the HUD.");
                ExpectDrunkScreen(screen, false);
                Require(Find<Transform>(scene).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0),
                    name + ": component has a missing script reference.");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
        return "PASS: Six shared HUD instances have valid prefab, actor, and drunk screen references.";
    }

    public static async Task<string> Run()
    {
        Require(Application.isPlaying, "Run the HUD verification in Play Mode.");
        var errors = new List<string>();
        Application.LogCallback log = (message, _, type) =>
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert) errors.Add(message);
        };
        Application.logMessageReceived += log;
        try
        {
            foreach (string name in Scenes)
            {
                var scene = await Load(name);
                var actor = Find<CharacterAbilityController>(scene).Single();
                Freeze(actor);
                var hud = Find<GameplayHud>(scene).Single();
                var screen = ReadDrunkScreen(hud);
                ExpectDrunkScreen(screen, false);
                if (name == "Day1")
                {
                    Require(actor.TrySetGrade(1), "Day1 character grade must still change.");
                    ExpectDrunkScreen(screen, true);
                    await Until(() => actor.WorldGrade == 1 && !actor.IsWorldPending, "Day1 world state did not follow the character.");
                    Require(hud.GetComponentInChildren<WorldStateFrame>() == null && hud.GetComponentInChildren<DrunkMeter>() == null,
                        "Day1 world frame or meter appeared during a world transition.");
                    Require(actor.HandleAction("Sober"), "Day1 K was not accepted.");
                    ExpectDrunkScreen(screen, false);
                    continue;
                }
                var frame = hud.GetComponentInChildren<WorldStateFrame>();
                var meter = hud.GetComponentInChildren<DrunkMeter>().GetComponent<Image>();
                Require(hud.Character == actor && !frame.raycastTarget && !meter.raycastTarget, name + ": invalid initial HUD binding.");
                ExpectGrade(meter, actor, 0);
                ExpectColor(frame, Sober);

                for (int grade = 1; grade <= actor.MaximumGrade; grade++)
                {
                    Require(actor.TrySetGrade(grade), name + ": could not raise the character grade.");
                    ExpectGrade(meter, actor, grade);
                    ExpectDrunkScreen(screen, true);
                }
                Require(actor.WorldGrade == 0 && actor.IsWorldDelayPending, name + ": world changed with the character.");
                await Until(() => FrameColor(frame, Waiting), name + ": no pending frame.");
                await Until(() => !actor.IsWorldPending && FrameColor(frame, Drunk), name + ": no committed drunk frame.");
                Require(actor.HandleAction("Sober"), name + ": K was not accepted.");
                ExpectGrade(meter, actor, actor.MaximumGrade - 1);
                ExpectDrunkScreen(screen, actor.Grade > 0);
                actor.ResetRuntime();
                ExpectGrade(meter, actor, 0);
                ExpectColor(frame, Sober);
                ExpectDrunkScreen(screen, false);

                hud.enabled = false;
                Require(!frame.enabled && !meter.enabled, name + ": disabling the HUD left a widget active.");
                Require(actor.TrySetGrade(1), name + ": disabled HUD changed gameplay.");
                ExpectDrunkScreen(screen, false);
                hud.enabled = true;
                ExpectGrade(meter, actor, 1);
                ExpectColor(frame, Waiting);
                ExpectDrunkScreen(screen, true);

                if (name == "JumpPractice") VerifyLoadoutAndRebinding(hud, actor, meter, frame);
            }

            await VerifyDeferred();
            await VerifyDay3Queue();
            Require(errors.Count == 0, string.Join("\n", errors));
            return "PASS: Drunk screen effect in six scenes, immediate grade art, delayed world frame, K/reset, shared target rebinding, runtime Loadout swap, terrain deferral and Day3 queue.";
        }
        finally { Application.logMessageReceived -= log; }
    }

    private static void VerifyLoadoutAndRebinding(GameplayHud hud, CharacterAbilityController actor, Image meter, WorldStateFrame frame)
    {
        var clone = Object.Instantiate(actor.gameObject, actor.transform.position + Vector3.up * 4f, actor.transform.rotation);
        try
        {
            var second = clone.GetComponent<CharacterAbilityController>();
            var oneCan = AssetDatabase.LoadAssetAtPath<CharacterLoadout>("Assets/Settings/Day2/Day2Loadout.asset");
            second.ApplyLoadout(oneCan);
            hud.BindTarget(second);
            Require(hud.Character == second && second.MaximumGrade == 1, "HUD did not switch to the one-can actor.");
            ExpectGrade(meter, second, 0);
            ExpectColor(frame, Sober);
            actor.ResetRuntime();
            Require(actor.TrySetGrade(1), "Could not update the previous actor.");
            ExpectGrade(meter, second, 0);
            ExpectColor(frame, Sober);
            Require(second.TrySetGrade(1), "Could not update the bound actor.");
            ExpectGrade(meter, second, 1);
            var runner = AssetDatabase.LoadAssetAtPath<CharacterLoadout>("Assets/Settings/CharacterAbilities/RunnerLoadout.asset");
            second.ApplyLoadout(runner);
            Require(second.MaximumGrade == actor.MaximumGrade, "Shared actor did not apply the Runner Loadout.");
            ExpectGrade(meter, second, 0);
            hud.BindTarget(actor);
            ExpectGrade(meter, actor, 1);
            ExpectColor(frame, Waiting);
        }
        finally
        {
            hud.BindTarget(actor);
            Object.Destroy(clone);
        }
    }

    private static async Task VerifyDeferred()
    {
        var scene = await Load("SkillSandbox");
        var actor = Find<CharacterAbilityController>(scene).Single();
        Freeze(actor);
        var feedback = Find<WorldStateFeedback>(scene).Single();
        var frame = feedback.GetComponentInChildren<WorldStateFrame>();
        var holder = new GameObject("Feedback verification terrain");
        SceneManager.MoveGameObjectToScene(holder, scene);
        try
        {
            holder.SetActive(false);
            var content = new GameObject("Content");
            content.transform.SetParent(holder.transform);
            content.transform.position = actor.transform.position;
            content.AddComponent<BoxCollider2D>().size = new Vector2(2f, 3f);
            content.SetActive(false);
            var source = holder.AddComponent<WorldStageObject>();
            var data = new SerializedObject(source);
            data.FindProperty("content").objectReferenceValue = content;
            data.ApplyModifiedPropertiesWithoutUndo();
            holder.SetActive(true);
            source.BindTarget(actor);
            feedback.BindTarget(actor);
            Physics2D.SyncTransforms();
            Require(actor.TrySetGrade(1), "Could not start the sandbox world transition.");
            await Until(() => actor.WorldGrade == 1 && !actor.IsWorldDelayPending, "Sandbox world did not commit.");
            Require(source.IsDeferred && !content.activeSelf && actor.IsWorldPending, "Occupied terrain did not defer.");
            ExpectColor(frame, Waiting);
            actor.Motor.Relocate(actor.Motor.Position + Vector2.up * 5f);
            Physics2D.SyncTransforms();
            await Until(() => content.activeSelf && !actor.IsWorldPending && FrameColor(frame, Drunk),
                "World frame did not settle after the terrain became safe.");
        }
        finally { Object.Destroy(holder); }
    }

    private static async Task VerifyDay3Queue()
    {
        var scene = await Load("Day3");
        var actor = Find<CharacterAbilityController>(scene).Single();
        Freeze(actor);
        var frame = Find<WorldStateFrame>(scene).Single();
        var meter = Find<DrunkMeter>(scene).Single().GetComponent<Image>();
        Require(actor.TrySetGrade(1), "Could not queue the Day3 drunk world.");
        float secondAt = Time.time + 0.4f;
        await Until(() => Time.time >= secondAt, "Day3 timer did not advance.");
        Require(actor.TrySetGrade(0), "Could not queue the Day3 sober world.");
        await Until(() => actor.WorldGrade > 0, "Day3 first queued change did not commit.");
        ExpectGrade(meter, actor, 0);
        Require(actor.IsWorldDelayPending, "Day3 world collapsed two queued changes together.");
        ExpectColor(frame, Waiting);
        await Until(() => actor.WorldGrade == 0 && !actor.IsWorldPending && FrameColor(frame, Sober),
            "Day3 second queued change did not restore the sober frame.");
    }

    public static async Task<string> VisibleDay3Terrain()
    {
        var scene = SceneManager.GetActiveScene();
        Require(Application.isPlaying && scene.name == "Day3", "Run in Day3 Play Mode.");
        var actor = Find<CharacterAbilityController>(scene).Single();
        var observer = Find<WorldStageObject>(scene).First(stage => !stage.IsVisibleAtGrade(0) &&
            stage.Content.GetComponentsInChildren<BoxCollider2D>(true).Any(box => !box.isTrigger));
        var room = observer.GetComponentInParent<Day3Room>();
        var route = actor.GetComponent<Day3Route>();
        await Until(() => { route.EnterRoom(room.id); return route.CurrentRoom == room.id; }, "Could not enter the Day3 terrain test room.");
        Freeze(actor);
        Require(actor.TrySetGrade(1), "Could not activate the Day3 terrain state.");
        await Until(() => room.GetComponentsInChildren<LineRenderer>().Any(line => line.name == "Terrain Edge"),
            "No visible contours in the Day3 terrain test room.");
        return $"PASS: State-dependent terrain outlines rendered in Day3 room {room.id}.";
    }

    private static async Task<Scene> Load(string name)
    {
        var load = EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/{name}.unity", new LoadSceneParameters(LoadSceneMode.Single));
        await Until(() => load.isDone, "Scene did not load: " + name);
        var scene = SceneManager.GetActiveScene();
        await Until(() => Find<GameplayHud>(scene).Single().Character != null, "HUD did not bind: " + name);
        return scene;
    }

    private static void Freeze(CharacterAbilityController actor)
    {
        actor.GetComponent<PlayerInput>().DeactivateInput();
        actor.Body.constraints = RigidbodyConstraints2D.FreezeAll;
        actor.Body.gravityScale = 0f;
        actor.Body.linearVelocity = Vector2.zero;
        actor.ResetRuntime();
    }

    private static T[] Find<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

    private static (Image Frame, Image Dimmer) ReadDrunkScreen(GameplayHud hud)
    {
        var effect = hud.GetComponentInChildren<DrunkScreenEffect>();
        Require(effect != null && effect.enabled, "Drunk screen effect is missing or disabled.");
        var frame = effect.GetComponent<Image>();
        var dimmer = new SerializedObject(effect).FindProperty("dimmer").objectReferenceValue as Image;
        Require(frame != null && dimmer != null, "Drunk screen frame or dimmer is missing.");
        return (frame, dimmer);
    }

    private static void ExpectDrunkScreen((Image Frame, Image Dimmer) screen, bool visible)
    {
        Require(screen.Frame.enabled == visible && screen.Dimmer.enabled == visible,
            visible ? "Drunk screen effect did not appear." : "Drunk screen effect did not clear.");
    }

    private static void ExpectGrade(Image meter, CharacterAbilityController actor, int grade)
    {
        Require(actor.Grade == grade && meter.enabled && meter.sprite != null && meter.sprite.name == $"{grade} {actor.MaximumGrade} HUD",
            $"Expected grade {grade} of {actor.MaximumGrade} with matching sprite.");
    }

    private static bool FrameColor(WorldStateFrame frame, Color color) =>
        frame.enabled && frame.color.a > 0 && Mathf.Abs(frame.color.r - color.r) < 0.01f &&
        Mathf.Abs(frame.color.g - color.g) < 0.01f && Mathf.Abs(frame.color.b - color.b) < 0.01f;

    private static void ExpectColor(WorldStateFrame frame, Color color) =>
        Require(FrameColor(frame, color), $"Expected frame color {color}; got {frame.color}.");

    private static async Task Until(Func<bool> condition, string message)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            Require(stopwatch.Elapsed.TotalSeconds < 6, message);
            await Task.Delay(15);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
