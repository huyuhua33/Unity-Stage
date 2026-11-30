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

public static class VerifyD1HazardPulse
{
    private const string Folder = "verification/d1-hazard-pulse/";
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static T[] Find<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until)
        {
            Require(watch.Elapsed.TotalSeconds < seconds + 10f, "Unity frames stopped.");
            await Task.Delay(15);
        }
    }
    public static string Install()
    {
        Require(!EditorApplication.isPlaying, "Install in Edit Mode.");
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/Day1.unity");
        Require(scene.isLoaded && !scene.isDirty, "D1 must be loaded and saved.");
        int hazards = 0;
        foreach (var trigger in Find<LevelTrigger>())
        {
            var data = new SerializedObject(trigger);
            if (data.FindProperty("kind").enumValueIndex != (int)LevelTrigger.Kind.Hazard) continue;
            data.FindProperty("showHazardOutline").boolValue = true;
            data.FindProperty("pulseHazardOutline").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);
            hazards++;
        }
        EditorSceneManager.SaveScene(scene);
        Require(File.ReadAllBytes("Assets/Scenes/Day2.unity").SequenceEqual(File.ReadAllBytes(Folder + "before/Day2.unity")), "D2 scene changed.");
        return JsonConvert.SerializeObject(new { hazards, periodSeconds = 1.2f, states = "outline on / outline off", day2Unchanged = true });
    }
    private static void Capture(string name)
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
    }
    public static async Task<string> Run()
    {
        Require(Application.isPlaying, "Start D1 Play Mode.");
        int startFrame = Time.frameCount;
        var report = new List<object>();
        var errors = new List<string>();
        Application.LogCallback onLog = (message, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += onLog;
        try
        {
            foreach (string name in new[] { "Day1", "Day2" })
            {
                if (SceneManager.GetActiveScene().name != name)
                {
                    var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + name + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                    while (!load.isDone) await Task.Delay(15);
                }
                await Wait(0.3f);
                foreach (var narrative in Find<NarrativePlayer>()) narrative.enabled = false;
                var actor = Find<CharacterAbilityController>().Single();
                actor.GetComponent<PlayerInput>().DeactivateInput();
                actor.Body.constraints = RigidbodyConstraints2D.FreezeAll;
                actor.Body.gravityScale = 0f;
                actor.Body.linearVelocity = Vector2.zero;
                var effects = Find<HazardOutline>();
                Require(effects.Length > 0, name + ": no outlines.");
                Require(effects.All(effect => new SerializedObject(effect).FindProperty("pulse").boolValue == (name == "Day1")), name + ": wrong pulse scope.");
                int colliderCount = Find<Collider2D>().Length;
                var sampleEffect = effects.First(effect => effect.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name == "Hazard Outline") &&
                    new SerializedObject(effect.GetComponent<LevelTrigger>()).FindProperty("hazard").enumValueIndex ==
                        (int)(name == "Day1" ? CharacterHazardKind.BrokenGlass : CharacterHazardKind.Generic));
                var sample = sampleEffect.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Hazard Outline");
                var syncedGlass = name == "Day1" ? effects.Where(effect => effect.isActiveAndEnabled &&
                    new SerializedObject(effect.GetComponent<LevelTrigger>()).FindProperty("hazard").enumValueIndex == (int)CharacterHazardKind.BrokenGlass)
                    .SelectMany(effect => effect.GetComponentsInChildren<MeshRenderer>(true)).Where(r => r.name == "Hazard Outline").ToArray()
                    : Array.Empty<MeshRenderer>();
                var source = sample.transform.parent.GetComponent<SpriteRenderer>();
                Color sourceColour = source.color;
                float min = float.PositiveInfinity, max = 0f;
                bool? previous = null;
                int transitions = 0;
                var hitbox = sampleEffect.GetComponent<Collider2D>();
                bool hitboxEnabled = hitbox.enabled;
                bool dimShot = false, brightShot = false;
                float until = Time.time + 2.1f;
                while (Time.time < until)
                {
                    await Wait(0.04f);
                    bool visible = sample.gameObject.activeInHierarchy;
                    if (previous.HasValue && previous.Value != visible) transitions++;
                    previous = visible;
                    float value = visible ? 1f : 0f;
                    min = Mathf.Min(min, value); max = Mathf.Max(max, value);
                    if (name == "Day1")
                    {
                        Require(syncedGlass.Length >= 4 && syncedGlass.All(r => r.gameObject.activeInHierarchy == visible), "D1 danger outlines blink at different times.");
                        Require(source.enabled && source.gameObject.activeInHierarchy, "Blink hides the obstacle artwork.");
                        Require(hitbox.enabled == hitboxEnabled, "Blink changes hazard collision.");
                        Require(source.color == sourceColour, "Pulse changed source artwork tint.");
                        if (!dimShot && !visible) { Capture("D1-frame-off"); dimShot = true; }
                        if (!brightShot && visible) { Capture("D1-frame-on"); brightShot = true; }
                    }
                    else Require(visible, "D2 outline unexpectedly blinks.");
                }
                if (name == "Day1")
                {
                    Require(min == 0f && max == 1f && transitions >= 2 && dimShot && brightShot, "D1 did not alternate its outline on and off.");
                    sampleEffect.enabled = false;
                    await Wait(0.05f);
                    Require(!sample.gameObject.activeInHierarchy, "Disabled outline still visible.");
                    sampleEffect.enabled = true;
                    for (int i = 0; i < 8 && !sample.gameObject.activeInHierarchy; i++) await Wait(0.1f);
                    Require(sample.gameObject.activeInHierarchy, "Outline did not resume.");
                }
                Require(Find<Collider2D>().Length == colliderCount, "Pulse changed collision count.");
                report.Add(new { scene = name, outlines = effects.Length, synchronizedGlass = syncedGlass.Length, outlineOffObserved = min == 0f, outlineOnObserved = max == 1f, transitions, colliderCount, passed = true });
            }
            var shader = Shader.Find("OverMyDeadBody/HazardOutline");
            Require(shader.isSupported && !ShaderUtil.GetShaderMessages(shader).Any(m => m.severity.ToString() == "Error"), "Shader error.");
            Require(errors.Count == 0, string.Join("\n", errors));
            string json = JsonConvert.SerializeObject(new { passed = true, startFrame, endFrame = Time.frameCount, report, errors }, Formatting.Indented);
            File.WriteAllText(Folder + "play-verification.json", json);
            return json;
        }
        finally { Application.logMessageReceived -= onLog; }
    }
}
