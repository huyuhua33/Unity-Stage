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

public static class VerifyD3HazardBlink
{
    private const string Folder = "verification/d3-hazard-blink/";
    private static T[] Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until)
        {
            Require(watch.Elapsed.TotalSeconds < seconds + 10f, "Unity frames stopped.");
            await Task.Delay(10);
        }
    }
    private static bool Visible(HazardOutline effect) => effect.GetComponentsInChildren<MeshRenderer>(true)
        .Any(r => r.name == "Hazard Outline" && r.gameObject.activeInHierarchy);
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
            camera.targetTexture = target; camera.rect = new Rect(0f, 0f, 1f, 1f); camera.aspect = 1280f / 720f;
            var frame = camera.GetComponent<RoomCameraController>().CurrentRoomBounds;
            camera.orthographicSize = Mathf.Max(frame.height * 0.5f, frame.width / (2f * camera.aspect));
            camera.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
            File.WriteAllBytes(Folder + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = oldTarget; camera.rect = oldRect; camera.aspect = oldAspect; camera.orthographicSize = oldSize;
            RenderTexture.active = oldActive; Object.Destroy(image); RenderTexture.ReleaseTemporary(target);
        }
    }
    public static string Inventory()
    {
        if (Application.isPlaying) throw new Exception("Inventory in Edit Mode.");
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/Day3.unity");
        bool owned = !scene.isLoaded;
        if (owned) scene = EditorSceneManager.OpenScene("Assets/Scenes/Day3.unity", OpenSceneMode.Additive);
        try
        {
            var triggers = Find<LevelTrigger>(scene);
            string json = JsonConvert.SerializeObject(new
            {
                rooms = Find<Day3Room>(scene).Length,
                hazards = triggers.Where(t => new SerializedObject(t).FindProperty("kind").enumValueIndex == 0)
                    .Select(t => new { t.name, insideRoom = t.GetComponentInParent<Day3Room>() != null }).ToArray(),
                danger = Find<Day3Danger>(scene).Length,
                flames = Find<Day3Flame>(scene).Length,
                beams = Find<Day3Beam>(scene).Length,
                shutters = Find<Day3Shutter>(scene).Length,
                colliders = Find<Collider2D>(scene).Length,
                dirty = scene.isDirty
            }, Formatting.Indented);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "inventory.json", json);
            return json;
        }
        finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
    }

    public static async Task<string> Run()
    {
        Require(Application.isPlaying && SceneManager.GetActiveScene().name == "Day3", "Start D3 Play mode.");
        var scene = SceneManager.GetActiveScene();
        var reports = new List<object>();
        var errors = new List<string>();
        Application.LogCallback capture = (message, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += capture;
        int startFrame = Time.frameCount;
        try
        {
            await Wait(0.3f);
            var actor = Find<CharacterAbilityController>(scene).Single();
            actor.GetComponent<PlayerInput>().DeactivateInput();
            actor.Body.gravityScale = 0f; actor.Body.constraints = RigidbodyConstraints2D.FreezeAll; actor.Body.linearVelocity = Vector2.zero;
            int colliderCount = Find<Collider2D>(scene).Length;
            var dangers = Find<Day3Danger>(scene);
            var shutters = Find<Day3Shutter>(scene);
            var triggers = Find<LevelTrigger>(scene);
            foreach (int grade in new[] { 0, 1, 0 })
            {
                Require(actor.TrySetGrade(grade), "D3 world state request failed.");
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (actor.WorldGrade != grade || actor.IsWorldDelayPending)
                {
                    Require(watch.Elapsed.TotalSeconds < 6f, "D3 world state did not commit.");
                    await Wait(0.05f);
                }
                await Wait(0.1f);
                var owners = dangers.Cast<Behaviour>().Concat(shutters).Concat(triggers.Where(t => new SerializedObject(t).FindProperty("kind").enumValueIndex == 0)).ToArray();
                var active = owners.Where(o => o.isActiveAndEnabled).ToArray();
                Require(active.All(o => o.GetComponent<HazardOutline>() != null), "Active D3 danger has no outline.");
                Require(active.All(o => new SerializedObject(o.GetComponent<HazardOutline>()).FindProperty("pulse").boolValue), "D3 danger does not blink.");
                Require(triggers.Where(t => new SerializedObject(t).FindProperty("kind").enumValueIndex != 0).All(t => t.GetComponent<HazardOutline>() == null), "Checkpoint/exit marked dangerous.");
                var glasses = dangers.Where(d => d.isActiveAndEnabled && d.GetComponent<Day3Faller>() == null && d.GetComponent<Collider2D>().enabled)
                    .Select(d => d.GetComponent<HazardOutline>()).ToArray();
                Require(glasses.Length >= 2, "Not enough persistent danger outlines to compare.");
                var lastShutter = new Dictionary<Day3Shutter, bool>();
                bool sawOn = false, sawOff = false;
                int transitions = 0; bool? previous = null;
                float until = Time.time + 2.9f;
                while (Time.time < until)
                {
                    await Wait(0.06f);
                    bool visible = Visible(glasses[0]);
                    Require(glasses.All(g => Visible(g) == visible), "D3 danger outlines are out of sync.");
                    if (previous.HasValue && previous.Value != visible) transitions++;
                    previous = visible;
                    if (visible && !sawOn) { sawOn = true; Capture("D3-grade-" + grade + "-on"); }
                    if (!visible && !sawOff) { sawOff = true; Capture("D3-grade-" + grade + "-off"); }
                    foreach (var shutter in shutters.Where(s => s.isActiveAndEnabled))
                    {
                        bool enabled = shutter.Slab.enabled;
                        // Compare stable collision states, allowing LateUpdate to follow a physics transition.
                        if (lastShutter.TryGetValue(shutter, out bool last) && last == enabled)
                            Require(Visible(shutter.GetComponent<HazardOutline>()) == (enabled && visible), "Shutter marks an inactive slab or ignores the shared blink.");
                        lastShutter[shutter] = enabled;
                    }
                }
                Require(sawOn && sawOff && transitions >= 3, "D3 outline did not repeatedly blink on/off.");
                Require(Find<Collider2D>(scene).Length == colliderCount, "Outlines added or removed collisions.");
                reports.Add(new { grade, activeDangerOwners = active.Length, synchronizedDangers = glasses.Length, shutters = shutters.Length, transitions, colliderCount, passed = true });
            }
            Require(errors.Count == 0, string.Join("\n", errors));
            string json = JsonConvert.SerializeObject(new { passed = true, startFrame, endFrame = Time.frameCount, reports, errors }, Formatting.Indented);
            File.WriteAllText(Folder + "play-verification.json", json); return json;
        }
        catch (Exception error)
        {
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, error = error.ToString(), reports, errors }, Formatting.Indented)); throw;
        }
        finally { Application.logMessageReceived -= capture; }
    }
}
