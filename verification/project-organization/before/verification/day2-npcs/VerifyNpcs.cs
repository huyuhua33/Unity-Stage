using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using OverMyDeadBody.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class VerifyNpcs
{
    private static readonly string Output = "verification/day2-npcs/";
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static GameObject[] Objects(Scene scene) => scene.GetRootGameObjects()
        .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
    private static string SpritePath(Day3Bottle bottle) => AssetDatabase.GetAssetPath(bottle.GetComponentInChildren<SpriteRenderer>(true).sprite);

    public static string SaveCaptures()
    {
        const string captureFolder = "Assets/verification/day2-npcs";
        foreach (string name in new[] { "gameplay.png", "cyclist-gameplay.png" })
            File.WriteAllBytes(Output + name, File.ReadAllBytes(captureFolder + "/" + name));
        AssetDatabase.DeleteAsset(captureFolder);
        if (Directory.Exists("Assets/verification") && !Directory.EnumerateFileSystemEntries("Assets/verification").Any())
            AssetDatabase.DeleteAsset("Assets/verification");
        return "Stored native Game View evidence outside Assets and removed temporary imported captures.";
    }

    public static string Audit()
    {
        Require(!EditorApplication.isPlaying, "Audit the saved scene outside Play mode.");
        var scene = SceneManager.GetActiveScene();
        Require(scene.path == "Assets/Scenes/Day2.unity", "Open Day2 first.");
        var objects = Objects(scene);
        foreach (var go in objects)
        {
            Require(PrefabUtility.IsPartOfPrefabInstance(go), "Unconnected GameObject: " + go.name);
            Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) == 0, "Missing script: " + go.name);
        }
        foreach (string path in new[] { NpcPrefabBuilder.DrunkPrefabPath, NpcPrefabBuilder.SisterPrefabPath })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(prefab != null, "Missing NPC Prefab " + path);
            var colliders = prefab.GetComponentsInChildren<Collider2D>();
            Require(colliders.All(c => c.isTrigger) && prefab.GetComponent<PlatformerInput>() == null,
                "NPC accidentally blocks the player or receives player input.");
            if (path == NpcPrefabBuilder.DrunkPrefabPath)
            {
                Require(colliders.Length == 1 && colliders[0].name == "Visual" && colliders[0].GetComponent<StageOneZone>() != null,
                    "Drunk hazard is not attached to the animated body.");
                Require(colliders[0].attachedRigidbody != null && colliders[0].attachedRigidbody.bodyType == RigidbodyType2D.Kinematic,
                    "Drunk hazard is missing its kinematic body.");
            }
            else Require(colliders.Length == 0, "Cyclist unexpectedly became an obstacle.");
            Require(objects.Count(g => PrefabUtility.IsAnyPrefabInstanceRoot(g) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == path) == 1,
                "NPC scene instance missing or duplicated: " + path);
            var animator = prefab.GetComponent<Animator>();
            Require(animator != null && animator.runtimeAnimatorController != null, "NPC Animator not bound.");
            var clip = animator.runtimeAnimatorController.animationClips.Single();
            Require(AnimationUtility.GetAnimationClipSettings(clip).loopTime, "NPC does not loop.");
            var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
            var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
            Require(keys.Select(k => k.value).Distinct().Count() == 8 && keys.All(k => k.value != null), "NPC is missing original animation frames.");
            Require(Mathf.Abs(keys[1].time - 0.13f) < 0.001f, "NPC timing differs from source GIF.");
        }
        Require(AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/NPCs" }).Length == 2,
            "Unexpected extra NPC: Fart must remain player-ability art.");
        var day2Beer = objects.SelectMany(g => g.GetComponents<Day3Bottle>()).ToArray();
        Require(day2Beer.Length == 4 && day2Beer.All(b => SpritePath(b) == NpcPrefabBuilder.BeerSpritePath), "Day2 beer is not shared.");
        foreach (string path in new[] { "Assets/Prefabs/Day2/Props/Beer Pickup.prefab", "Assets/Prefabs/Day3/Bottle.prefab" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(SpritePath(prefab.GetComponent<Day3Bottle>()) == NpcPrefabBuilder.BeerSpritePath, "Pickup Prefab uses old beer art: " + path);
        }

        var day3 = SceneManager.GetSceneByPath("Assets/Scenes/Day3.unity");
        bool owned = !day3.isLoaded;
        if (owned) day3 = EditorSceneManager.OpenScene("Assets/Scenes/Day3.unity", OpenSceneMode.Additive);
        int day3Count;
        try
        {
            var bottles = Objects(day3).SelectMany(g => g.GetComponents<Day3Bottle>()).ToArray();
            day3Count = bottles.Length;
            Require(day3Count > 0 && bottles.All(b => SpritePath(b) == NpcPrefabBuilder.BeerSpritePath), "Day3 scene contains old pickup art overrides.");
        }
        finally { if (owned) EditorSceneManager.CloseScene(day3, true); }
        string result = $"PASS: two reusable, eight-frame NPC Prefabs at source 130ms timing; one instance each in Day2; all {objects.Length} scene objects remain Prefab instances; Drunk has a moving kinematic hazard trigger; cyclist remains ambient; neither has player input/blocking collision; Fart excluded; all 4 Day2 and {day3Count} Day3 pickups use the specified shared Beer sprite.";
        File.WriteAllText(Output + "scene-audit.txt", result);
        return result;
    }

    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(12);
    }

    public static async Task<string> Runtime()
    {
        Require(EditorApplication.isPlaying, "Start Day2 Play mode first.");
        Application.runInBackground = true;
        var errors = new List<string>();
        Application.LogCallback log = (message, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message);
        };
        Application.logMessageReceived += log;
        string result;
        try
        {
            var drunk = GameObject.Find("Drunk");
            var sister = GameObject.Find("Amitabha Sister");
            var frames = new HashSet<Sprite>[] { new HashSet<Sprite>(), new HashSet<Sprite>() };
            var visuals = new[] { drunk.GetComponentInChildren<SpriteRenderer>(), sister.GetComponentInChildren<SpriteRenderer>() };
            var positions = new List<float>();
            bool left = false, right = false;
            float until = Time.time + 9f;
            while (Time.time < until)
            {
                for (int i = 0; i < 2; i++) frames[i].Add(visuals[i].sprite);
                positions.Add(visuals[1].transform.localPosition.x);
                left |= visuals[1].flipX; right |= !visuals[1].flipX;
                await Wait(0.045f);
            }
            Require(frames.All(f => f.Count == 8), "NPC Animator failed to show all eight supplied frames.");
            Require(positions.Max() - positions.Min() > 3.5f && positions.Min() >= -0.01f && positions.Max() <= 3.76f && left && right,
                "Cyclist did not ride/turn within the authored clear-road patrol.");
            Require(Mathf.Abs(visuals[1].bounds.min.y - 1.25f) < 0.05f, "Cyclist foot pivot left the road.");
            Require(errors.Count == 0, "Runtime errors: " + string.Join(";", errors));
            result = "PASS: both native Animators display all eight supplied frames in Play mode; the cyclist rides 3.75 units in each direction, turns to face travel, loops and keeps its road baseline; no runtime errors.";
        }
        catch (Exception e) { result = "FAIL: " + e; }
        finally { Application.logMessageReceived -= log; }
        File.WriteAllText(Output + "runtime-verification.txt", result);
        return result;
    }
}
