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
using UnityEngine.SceneManagement;

public static class TunnelSpikeDifficulty
{
    private const float Width = 1.2f;
    private const float Height = 0.234375f;
    private static BoxCollider2D Spikes() => UnityEngine.Object.FindObjectsByType<BoxCollider2D>(FindObjectsInactive.Include).Single(c => c.name == "Glass 3120");
    private static void Resize(BoxCollider2D box)
    {
        Physics2D.SyncTransforms();
        float bottom = box.bounds.min.y;
        Vector3 scale = box.transform.localScale;
        scale.x *= Width / box.bounds.size.x;
        scale.y *= Height / box.bounds.size.y;
        box.transform.localScale = scale;
        Physics2D.SyncTransforms();
        box.transform.position += Vector3.up * (bottom - box.bounds.min.y);
        Physics2D.SyncTransforms();
    }
    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Run in Edit Mode.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Day1.unity" || scene.isDirty) throw new Exception("Open saved Day1 first.");
        Directory.CreateDirectory("verification/tunnel-spikes/before");
        const string backup = "verification/tunnel-spikes/before/Day1.unity";
        if (!File.Exists(backup)) File.Copy(scene.path, backup);
        var box = Spikes();
        var before = new { width = box.bounds.size.x, height = box.bounds.size.y, bottom = box.bounds.min.y };
        Resize(box);
        PrefabUtility.RecordPrefabInstancePropertyModifications(box.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string json = JsonConvert.SerializeObject(new { before, after = new { width = box.bounds.size.x, height = box.bounds.size.y, bottom = box.bounds.min.y } }, Formatting.Indented);
        File.WriteAllText("verification/tunnel-spikes/change.json", json);
        return json;
    }
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        DateTime deadline = DateTime.UtcNow.AddSeconds(12);
        while (Time.time < until)
        {
            if (DateTime.UtcNow > deadline) throw new Exception("Player loop stopped.");
            await Task.Delay(8);
        }
    }
    private static void Capture()
    {
        var camera = Camera.main;
        Vector3 position = camera.transform.position;
        var oldActive = RenderTexture.active;
        var oldTarget = camera.targetTexture;
        var target = new RenderTexture(1280, 720, 24);
        var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.transform.position = new Vector3(50f, 5.625f, -10f);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            texture.Apply();
            File.WriteAllBytes("verification/tunnel-spikes/after.png", texture.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = oldTarget;
            camera.transform.position = position;
            RenderTexture.active = oldActive;
            UnityEngine.Object.Destroy(texture);
            UnityEngine.Object.Destroy(target);
        }
    }
    public static async Task<string> Verify()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "Day1") throw new Exception("Run in Day1 Play Mode.");
        Directory.CreateDirectory("verification/tunnel-spikes");
        var box = Spikes();
        var actor = UnityEngine.Object.FindAnyObjectByType<CharacterAbilityController>();
        var motor = actor.Motor;
        var input = actor.GetComponent<PlatformerInput>();
        var progress = actor.GetComponent<LevelProgressController>();
        foreach (var story in UnityEngine.Object.FindObjectsByType<LevelNarrative>()) story.enabled = false;
        foreach (var player in UnityEngine.Object.FindObjectsByType<NarrativePlayer>()) { player.Cancel(); player.enabled = false; }
        input.enabled = true;
        input.SetOverride(true);
        var checks = new List<object>();
        Exception failure = null;
        try
        {
            if (motor.AirJumpEnabled) throw new Exception("Verification must use the actual normal-jump loadout.");
            foreach (int direction in new[] { 1, -1 })
            {
                input.Feed(0f, false);
                actor.ResetRuntime();
                motor.Respawn(new Vector2(direction == 1 ? 46.5f : 53f, 1.81375f));
                await Wait(0.12f);
                input.Feed(direction, false);
                float until = Time.time + 4f;
                while (Time.time < until)
                {
                    if (progress.IsReacting) throw new Exception("Hit spikes before takeoff: position=" + motor.Position + "; carry=" + motor.Carry);
                    bool ready = direction == 1 ? motor.IsGrounded && Mathf.Abs(motor.Carry) < 0.01f && motor.Position.x > 47.8f
                        : motor.IsGrounded && motor.Position.x < 51.85f;
                    if (ready) break;
                    await Wait(0.01f);
                }
                if (!motor.IsGrounded || Time.time >= until) throw new Exception("Could not reach the real takeoff: " + motor.Position);
                Vector2 takeoff = motor.Position;
                input.Feed(direction, true);
                input.Press("Jump");
                bool airborne = false, cleared = false;
                until = Time.time + 2f;
                while (Time.time < until)
                {
                    await Wait(0.01f);
                    if (progress.IsReacting) throw new Exception("Spike contact during jump: " + motor.Position);
                    airborne |= !motor.IsGrounded;
                    cleared |= direction == 1 ? actor.Shape.bounds.min.x > box.bounds.max.x + 0.05f : actor.Shape.bounds.max.x < box.bounds.min.x - 0.05f;
                    if (airborne && cleared && motor.IsGrounded) break;
                }
                input.Feed(0f, false);
                if (!airborne || !cleared || !motor.IsGrounded) throw new Exception("Could not land beyond spikes: " + motor.Position);
                checks.Add(new { direction = direction == 1 ? "left to right" : "right to left", takeoff = takeoff.ToString(), landing = motor.Position.ToString(), activeHazard = box.enabled && box.isTrigger,
                    normalJump = true, conveyorCarry = motor.Carry });
            }
            Capture();
        }
        catch (Exception error) { failure = error; }
        finally { input.Feed(0f, false); input.SetOverride(false); }
        string json = JsonConvert.SerializeObject(new { passed = failure == null, width = box.bounds.size.x, height = box.bounds.size.y, checks, failure = failure?.ToString(),
            scope = "Independent crossings begin on each real conveyor. Damage and conveyor motion stay active; no ability, air jump, or teleport is used during a crossing." }, Formatting.Indented);
        File.WriteAllText("verification/tunnel-spikes/play-verification.json", json);
        return json;
    }
}
