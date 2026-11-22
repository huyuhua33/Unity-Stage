using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InspectReferenceLimits
{
    const string Folder = "verification/d2-reference-limits/";
    public static string Before()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty) throw new Exception("Requires a saved Edit scene.");
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Day2.unity");
        Directory.CreateDirectory(Folder + "before");
        if (!File.Exists(Folder + "before/Day2.unity")) File.Copy(scene.path, Folder + "before/Day2.unity");
        return Capture("before");
    }
    public static string After() => Capture("after");
    static string Capture(string label)
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().path != "Assets/Scenes/Day2.unity")
            throw new Exception("Open the saved D2 Edit scene before capturing reference limits.");
        Physics2D.SyncTransforms();
        var scene = SceneManager.GetActiveScene();
        var colliders = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Collider2D>(true))
            .Where(c => !c.isTrigger && c.GetComponent<PlatformerMotor>() == null).ToArray();
        var rows = colliders.Select(c => new {
            path = PathOf(c.transform), c.enabled, active = c.gameObject.activeInHierarchy,
            type = c.GetType().Name, position = new[] { c.transform.position.x, c.transform.position.y },
            min = new[] { c.bounds.min.x, c.bounds.min.y }, max = new[] { c.bounds.max.x, c.bounds.max.y }, c.usedByEffector
        }).ToArray();
        var solidRows = Enumerable.Range(0, 18).Select(y => new string(Enumerable.Range(0, 256).Select(x => {
            var point = new Vector2((x + 0.5f) * 0.625f, (17.5f - y) * 0.625f);
            return colliders.Any(c => c.enabled && c.gameObject.activeInHierarchy && !c.usedByEffector && c.OverlapPoint(point)) ? '#' : '.';
        }).ToArray())).ToArray();
        var placements = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .Select(t => new { path = PathOf(t), position = new[] { t.position.x, t.position.y, t.position.z },
                scale = new[] { t.localScale.x, t.localScale.y, t.localScale.z } }).ToArray();
        File.WriteAllText(Folder + label + "-colliders.json", JsonConvert.SerializeObject(new { rows, solidRows, placements }, Formatting.Indented));
        return JsonConvert.SerializeObject(new { label, count = rows.Length, solidRows });
    }
    static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
