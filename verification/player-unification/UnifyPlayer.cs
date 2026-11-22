using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Newtonsoft.Json;

public static class UnifyPlayer
{
    public const string PlayerPath = "Assets/Prefabs/Runner.prefab";
    private const string Art = "Assets/Art/Characters/Protagonist/";
    private const string Report = "verification/player-unification/";
    private static readonly string[] Retired = {
        "Assets/Prefabs/Day2/Characters/Runner Day2.prefab",
        "Assets/Prefabs/Abilities/RunnerAbilities.prefab"
    };
    private static readonly string[] MotorFields = {
        "moveSpeed", "acceleration", "groundJumpSpeed", "airJumpSpeed", "coyoteTime", "jumpBuffer"
    };

    [Serializable] public class ActorSettings
    {
        public string scene, name, source, loadout;
        public Vector3 position, scale, visualPosition, visualScale;
        public float gravity;
        public float[] movement;
        public int sortingOrder;
        public string rootId, motorId, actorId;
    }
    [Serializable] public class SceneReport { public List<ActorSettings> actors = new(); }

    public static string Install()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes first.");
        Directory.CreateDirectory(Report);
        Scene original = SceneManager.GetActiveScene();
        var baseline = new SceneReport();
        var after = new SceneReport();
        var clips = CreateClips();
        ConfigureController(clips);
        var prefab = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var visual = prefab.GetComponentInChildren<RunnerAnimator>(true);
            var so = new SerializedObject(visual);
            so.FindProperty("character").objectReferenceValue = prefab.GetComponent<CharacterAbilityController>();
            so.FindProperty("drink").objectReferenceValue = clips["Drink"];
            so.FindProperty("fart").objectReferenceValue = clips["Fart"];
            so.ApplyModifiedPropertiesWithoutUndo();
            visual.GetComponent<SpriteRenderer>().sprite = Frame("Idle", 1);
            PrefabUtility.SaveAsPrefabAsset(prefab, PlayerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
        // Preserve loaded scenes, scene-local event references, and each level's effective values.
        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Scene scene = SceneManager.GetSceneByPath(path);
            bool owned = !scene.isLoaded;
            if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                bool changed = false;
                foreach (var actor in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CharacterAbilityController>(true)))
                {
                    var before = Capture(actor);
                    baseline.actors.Add(before);
                    if (Retired.Contains(before.source))
                    {
                        var references = CaptureReferences(scene, actor.gameObject);
                        PrefabUtility.ReplacePrefabAssetOfPrefabInstance(actor.gameObject, source, new PrefabReplacingSettings {
                            objectMatchMode = ObjectMatchMode.ByHierarchy,
                            prefabOverridesOptions = PrefabOverridesOptions.KeepAllPossibleOverrides,
                            changeRootNameToAssetName = false
                        }, InteractionMode.AutomatedAction);
                        Restore(actor, before);
                        foreach (var reference in references)
                        {
                            var data = new SerializedObject(reference.Item1);
                            if (data.FindProperty(reference.Item2)?.objectReferenceValue != reference.Item3)
                                throw new Exception("Scene reference changed: " + path + " " + reference.Item2);
                        }
                        changed = true;
                    }
                    var current = Capture(actor);
                    string expected = before.source;
                    before.source = current.source;
                    if (Serialize(new[] { before }) != Serialize(new[] { current }))
                        throw new Exception("Player settings changed in " + path);
                    before.source = expected;
                    after.actors.Add(current);
                }
                if (changed) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            }
            finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
        }
        SceneManager.SetActiveScene(original);
        File.WriteAllText(Report + "scene-before.json", Serialize(baseline.actors));
        File.WriteAllText(Report + "scene-after.json", Serialize(after.actors));
        // All scene instances have been migrated; remove only the two explicitly confirmed versions.
        foreach (string path in Retired)
        {
            if (!File.Exists(path)) continue;
            var dependants = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) &&
                (p.EndsWith(".unity") || p.EndsWith(".prefab") || p.EndsWith(".asset")) && p != path &&
                AssetDatabase.GetDependencies(p, false).Contains(path)).ToArray();
            if (dependants.Length > 0) throw new Exception("Retired player still referenced: " + string.Join(", ", dependants));
            if (!AssetDatabase.DeleteAsset(path)) throw new Exception("Could not retire " + path);
        }
        AssetDatabase.SaveAssets();
        return "Unified " + after.actors.Count + " scene players; preserved settings and scene references; installed 8 animation families.";
    }

    public static string Serialize(IEnumerable<ActorSettings> values) => JsonConvert.SerializeObject(values.Select(a => new {
        a.scene, a.name, a.source, a.loadout, position = new[] { a.position.x, a.position.y, a.position.z },
        scale = new[] { a.scale.x, a.scale.y, a.scale.z }, visualPosition = new[] { a.visualPosition.x, a.visualPosition.y, a.visualPosition.z },
        visualScale = new[] { a.visualScale.x, a.visualScale.y, a.visualScale.z }, a.gravity, a.movement, a.sortingOrder,
        a.rootId, a.motorId, a.actorId
    }), Formatting.Indented);

    public static ActorSettings Capture(CharacterAbilityController actor)
    {
        var visual = actor.GetComponentInChildren<RunnerAnimator>(true);
        var motor = actor.GetComponent<PlatformerMotor>();
        var data = new SerializedObject(motor);
        return new ActorSettings {
            scene = actor.gameObject.scene.path, name = actor.name,
            source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(actor.gameObject),
            loadout = AssetDatabase.GetAssetPath(new SerializedObject(actor).FindProperty("initialLoadout").objectReferenceValue),
            position = actor.transform.position, scale = actor.transform.localScale,
            visualPosition = visual.transform.localPosition, visualScale = visual.transform.localScale,
            gravity = actor.GetComponent<Rigidbody2D>().gravityScale,
            movement = MotorFields.Select(f => data.FindProperty(f).floatValue).ToArray(),
            sortingOrder = visual.GetComponent<SpriteRenderer>().sortingOrder,
            rootId = actor.gameObject.GetEntityId().ToString(), motorId = motor.GetEntityId().ToString(), actorId = actor.GetEntityId().ToString()
        };
    }

    private static void Restore(CharacterAbilityController actor, ActorSettings saved)
    {
        var data = new SerializedObject(actor);
        data.FindProperty("initialLoadout").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CharacterLoadout>(saved.loadout);
        data.ApplyModifiedPropertiesWithoutUndo();
        var motor = actor.GetComponent<PlatformerMotor>();
        data = new SerializedObject(motor);
        for (int i = 0; i < MotorFields.Length; i++) data.FindProperty(MotorFields[i]).floatValue = saved.movement[i];
        data.ApplyModifiedPropertiesWithoutUndo();
        var body = actor.GetComponent<Rigidbody2D>(); body.gravityScale = saved.gravity;
        var visual = actor.GetComponentInChildren<RunnerAnimator>(true);
        var renderer = visual.GetComponent<SpriteRenderer>(); renderer.sortingOrder = saved.sortingOrder;
        actor.name = saved.name;
        actor.transform.position = saved.position; actor.transform.localScale = saved.scale;
        visual.transform.localPosition = saved.visualPosition; visual.transform.localScale = saved.visualScale;
        foreach (Object target in new Object[] { actor, motor, body, renderer, actor.gameObject, actor.transform, visual.transform })
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }

    private static List<Tuple<Object, string, Object>> CaptureReferences(Scene scene, GameObject player)
    {
        var targets = new HashSet<Object>(player.GetComponentsInChildren<Component>(true).Cast<Object>());
        foreach (var t in player.GetComponentsInChildren<Transform>(true)) targets.Add(t.gameObject);
        var result = new List<Tuple<Object, string, Object>>();
        foreach (var component in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).Where(c => c != null))
        {
            var iterator = new SerializedObject(component).GetIterator();
            while (iterator.Next(true))
                if (iterator.propertyType == SerializedPropertyType.ObjectReference && targets.Contains(iterator.objectReferenceValue))
                    result.Add(Tuple.Create((Object)component, iterator.propertyPath, iterator.objectReferenceValue));
        }
        return result;
    }

    private static Sprite Frame(string family, int index)
    {
        string prefix = family == "GlassDeath" ? "step_death" : family.ToLowerInvariant();
        string extension = family == "Fart" ? ".PNG" : ".png";
        return AssetDatabase.LoadAssetAtPath<Sprite>(Art + family + "/" + prefix + "_" + index + extension)
            ?? throw new Exception("Missing source frame: " + family + " " + index);
    }

    private static Dictionary<string, AnimationClip> CreateClips()
    {
        var result = new Dictionary<string, AnimationClip>();
        foreach (string family in new[] { "Idle", "Run", "Jump", "Fall", "Drink", "Fart", "Electrocute", "GlassDeath" })
        {
            foreach (string file in Directory.GetFiles(Art + family).Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase)))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                settings.spriteMode = (int)SpriteImportMode.Single; settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spritePivot = new Vector2(.5f, .5f); settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.textureType = TextureImporterType.Sprite; importer.spritePixelsPerUnit = 100f;
                importer.maxTextureSize = 512; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            }
            string path = family == "Electrocute" || family == "GlassDeath" ? "Assets/Animation/CharacterHazards/" + family + ".anim"
                : "Assets/Animation/Runner" + (family == "Jump" ? "Air" : family) + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            clip.name = "Runner" + family; clip.frameRate = family == "Fart" ? 150f : 100f;
            int count = family == "Idle" ? 3 : family == "Drink" ? 7 : 8;
            float[] durations = family == "Electrocute" ? new[] { .14f,.09f,.08f,.08f,.08f,.08f,.08f,.25f }
                : family == "GlassDeath" ? new[] { .08f,.06f,.07f,.08f,.1f,.1f,.1f,.9f }
                : Enumerable.Repeat(family == "Idle" ? .2f : family == "Fart" ? .13f / 1.5f : .14f, count).ToArray();
            var keys = new List<ObjectReferenceKeyframe>(); float time = 0f;
            for (int i = 0; i < count; i++) { keys.Add(new ObjectReferenceKeyframe { time = time, value = Frame(family, i + 1) }); time += durations[i]; }
            keys.Add(new ObjectReferenceKeyframe { time = time - 1f / clip.frameRate, value = keys.Last().value });
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys.ToArray());
            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = family == "Idle" || family == "Run" || family == "Fall";
            clipSettings.stopTime = time; AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
            EditorUtility.SetDirty(clip); result.Add(family, clip);
        }
        return result;
    }

    private static void ConfigureController(Dictionary<string, AnimationClip> clips)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animation/Runner.controller");
        foreach (var item in new[] { ("VerticalSpeed", AnimatorControllerParameterType.Float), ("Action", AnimatorControllerParameterType.Int) })
            if (!controller.parameters.Any(p => p.name == item.Item1)) controller.AddParameter(item.Item1, item.Item2);
        var machine = controller.layers[0].stateMachine;
        foreach (var state in machine.states)
            foreach (var transition in state.state.transitions) state.state.RemoveTransition(transition);
        foreach (var transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
        foreach (var family in new[] { "Electrocute", "GlassDeath", "Drink", "Fart", "Idle", "Run", "Jump", "Fall" })
        {
            string name = family == "Jump" ? "Air" : family == "Electrocute" ? "Electrocuted" : family == "GlassDeath" ? "Glass Death" : family;
            var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name);
            state.motion = clips[family]; state.writeDefaultValues = true;
            var t = machine.AddAnyStateTransition(state); t.duration = 0f; t.hasExitTime = false; t.canTransitionToSelf = false;
            int hazard = family == "Electrocute" ? 1 : family == "GlassDeath" ? 2 : 0;
            t.AddCondition(AnimatorConditionMode.Equals, hazard, "Hazard");
            if (hazard != 0) continue;
            int action = family == "Drink" ? 1 : family == "Fart" ? 2 : 0;
            t.AddCondition(AnimatorConditionMode.Equals, action, "Action");
            if (action != 0) continue;
            bool grounded = family == "Idle" || family == "Run";
            t.AddCondition(grounded ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "Grounded");
            if (grounded) t.AddCondition(family == "Idle" ? AnimatorConditionMode.Less : AnimatorConditionMode.Greater, .1f, "Speed");
            else t.AddCondition(family == "Jump" ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less, .01f, "VerticalSpeed");
            if (family == "Idle") machine.defaultState = state;
        }
        EditorUtility.SetDirty(controller);
    }
}
