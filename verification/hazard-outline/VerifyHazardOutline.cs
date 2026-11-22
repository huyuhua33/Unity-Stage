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
using Object = UnityEngine.Object;

public static class VerifyHazardOutline
{
    private const string Folder = "verification/hazard-outline/";
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static T[] Find<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects()
        .SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until)
        {
            Require(watch.Elapsed.TotalSeconds < seconds + 10, "Unity frames stopped advancing.");
            await Task.Delay(15);
        }
    }
    private static bool Visible(HazardOutline effect) => effect.GetComponentsInChildren<MeshRenderer>(true)
        .Any(r => r.name == "Hazard Outline" && r.gameObject.activeInHierarchy);
    private static async Task Capture(string name)
    {
        var camera = Camera.main;
        var oldTarget = camera.targetTexture;
        var oldActive = RenderTexture.active;
        var oldRect = camera.rect;
        float oldAspect = camera.aspect, oldSize = camera.orthographicSize;
        var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            camera.aspect = 1280f / 720f;
            var frame = camera.GetComponent<RoomCameraController>().CurrentRoomBounds;
            camera.orthographicSize = Mathf.Max(frame.height * 0.5f, frame.width / (2f * camera.aspect));
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes(Folder + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = oldTarget;
            camera.rect = oldRect;
            camera.aspect = oldAspect;
            camera.orthographicSize = oldSize;
            RenderTexture.active = oldActive;
            Object.Destroy(image);
            RenderTexture.ReleaseTemporary(target);
        }
        await Wait(0.05f);
    }
    public static string Install()
    {
        Require(!EditorApplication.isPlaying, "Install outside Play mode.");
        Directory.CreateDirectory(Folder);
        Shader shader = Shader.Find("OverMyDeadBody/HazardOutline");
        Require(shader != null, "Outline shader missing.");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Presentation"))
            AssetDatabase.CreateFolder("Assets/Resources", "Presentation");
        const string path = "Assets/Resources/Presentation/Hazard Outline.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        AssetDatabase.SaveAssetIfDirty(material);
        var messages = ShaderUtil.GetShaderMessages(shader);
        Require(!messages.Any(m => m.severity.ToString() == "Error"), string.Join("\n", messages.Select(m => m.message)));
        Require(shader.isSupported, "Outline shader unsupported.");
        var scenes = new List<object>();
        foreach (string name in new[] { "Day1", "Day2" })
        {
            string scenePath = "Assets/Scenes/" + name + ".unity";
            string backup = Folder + "before/" + scenePath;
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            if (!File.Exists(backup)) File.Copy(scenePath, backup);
            var scene = SceneManager.GetSceneByPath(scenePath);
            bool owned = !scene.isLoaded;
            if (owned) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                Require(!scene.isDirty, name + " has unsaved edits.");
                int count = 0;
                foreach (var trigger in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LevelTrigger>(true)))
                {
                    var settings = new SerializedObject(trigger);
                    if (settings.FindProperty("kind").enumValueIndex != (int)LevelTrigger.Kind.Hazard) continue;
                    settings.FindProperty("showHazardOutline").boolValue = true;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);
                    count++;
                }
                EditorSceneManager.SaveScene(scene);
                scenes.Add(new { name, hazards = count });
            }
            finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
        }
        string result = JsonConvert.SerializeObject(new { shaderSupported = true, scenes });
        File.WriteAllText(Folder + "scene-audit.json", result);
        return result;
    }
    public static async Task<string> Run()
    {
        Require(Application.isPlaying, "Start Day1 in Play mode.");
        int startFrame = Time.frameCount;
        var report = new List<object>();
        var errors = new List<string>();
        Application.LogCallback capture = (message, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += capture;
        try
        {
            foreach (string scene in new[] { "Day1", "Day2" })
            {
                if (SceneManager.GetActiveScene().name != scene)
                {
                    var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + scene + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                    while (!load.isDone) await Task.Delay(15);
                }
                await Wait(0.3f);
                foreach (var narrative in Find<NarrativePlayer>()) narrative.enabled = false;
                var actor = Find<CharacterAbilityController>().Single();
                actor.GetComponent<PlayerInput>().DeactivateInput();
                actor.Body.constraints = RigidbodyConstraints2D.FreezeAll;
                actor.Body.linearVelocity = Vector2.zero;
                actor.Body.gravityScale = 0f;
                var effects = Find<HazardOutline>();
                Require(effects.Length > 0, scene + ": missing hazard outlines.");
                Require(effects.All(e => e.enabled), scene + ": missing material.");
                var triggers = Find<LevelTrigger>();
                Require(triggers.Where(t => new SerializedObject(t).FindProperty("kind").enumValueIndex == 0)
                    .All(t => t.GetComponent<HazardOutline>() != null), "Hazard has no outline.");
                Require(triggers.Where(t => new SerializedObject(t).FindProperty("kind").enumValueIndex != 0)
                    .All(t => t.GetComponent<HazardOutline>() == null), "Checkpoint or exit marked dangerous.");
                Require(effects.SelectMany(e => e.GetComponentsInChildren<MeshRenderer>(true))
                    .Where(r => r.name == "Hazard Outline").All(r => !r.GetComponents<Collider2D>().Any()), "Outline added collisions.");
                int colliders = Find<Collider2D>().Length;

                if (scene == "Day1")
                {
                    foreach (var effect in effects) effect.enabled = false;
                    await Wait(0.1f);
                    Require(!effects.Any(Visible), "Disabled outline still draws.");
                    await Capture("Day1-before");
                    foreach (var effect in effects) effect.enabled = true;
                    await Wait(0.15f);
                    Require(effects.Any(Visible), "Outline did not return after enable.");
                    await Capture("Day1-after");
                    var example = effects.First(Visible);
                    var position = example.transform.position;
                    example.transform.position += Vector3.right * 0.2f;
                    await Wait(0.05f);
                    Require(example.GetComponentsInChildren<MeshRenderer>(true).All(r => r.transform.IsChildOf(example.transform)), "Outline detached from moving hazard.");
                    example.transform.position = position;
                }
                if (scene == "Day2")
                {
                    var electric = Find<Day2ElectricHazard>().First(e => e.isActiveAndEnabled);
                    var effect = electric.GetComponent<HazardOutline>();
                    bool sawOn = false, sawOff = false;
                    float until = Time.time + 4.2f;
                    while (Time.time < until)
                    {
                        await Wait(0.07f);
                        Require(Visible(effect) == electric.IsPowered, "Electric outline disagrees with powered hitbox.");
                        if (electric.IsPowered && !sawOn)
                        {
                            sawOn = true;
                            await Capture("Day2-powered");
                        }
                        else if (!electric.IsPowered && !sawOff)
                        {
                            sawOff = true;
                            await Capture("Day2-unpowered");
                        }
                    }
                    Require(sawOn && sawOff, "Did not observe both electric states.");
                    actor.TrySetGrade(1);
                    await Wait(3.3f);
                    Require(actor.WorldGrade == 1, "Outline affected world transition.");
                    actor.ResetRuntime();
                    await Wait(0.2f);
                    Require(actor.WorldGrade == 0, "World reset failed.");
                }
                Require(Find<Collider2D>().Length == colliders, scene + ": collider count changed.");
                report.Add(new { scene, outlines = effects.Length, colliders, passed = true });
            }
            Require(errors.Count == 0, string.Join("\n", errors));
            var result = new { passed = true, startFrame, endFrame = Time.frameCount, report, errors };
            string json = JsonConvert.SerializeObject(result, Formatting.Indented);
            File.WriteAllText(Folder + "play-verification.json", json);
            return json;
        }
        catch (Exception error)
        {
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, error = error.ToString(), report, errors }, Formatting.Indented));
            throw;
        }
        finally { Application.logMessageReceived -= capture; }
    }
}
