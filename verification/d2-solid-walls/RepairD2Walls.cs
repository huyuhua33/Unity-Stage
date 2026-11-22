using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RepairD2Walls
{
    const string Folder = "verification/d2-solid-walls/";
    const string ScenePath = "Assets/Scenes/Day2.unity";

    static Transform[] SceneTransforms() => SceneManager.GetActiveScene().GetRootGameObjects()
        .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();

    // Entity IDs remain stable while prefab assets update. Preserve every
    // placed transform, visual and gameplay component outside the intended fields.
    static Dictionary<string, string> Snapshot(IEnumerable<Transform> transforms) => transforms
        .SelectMany(t => t.GetComponents<Component>()).Where(c => c != null && !(c is BoxCollider2D) && !(c is PlatformEffector2D))
        .ToDictionary(c => c.GetEntityId().ToString(), c => EditorJsonUtility.ToJson(c));

    public static string Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ScenePath || scene.isDirty)
            throw new InvalidOperationException("Apply in the saved D2 Edit scene.");
        var layout = JObject.Parse(File.ReadAllText("Assets/Settings/Day2/Layout.json"));
        var definitions = layout["props"].Children<JObject>().ToArray();
        if (definitions.Length != 13) throw new InvalidOperationException("Expected thirteen fixed obstacles.");
        var before = Snapshot(SceneTransforms());
        var changes = new List<object>();
        foreach (var data in definitions)
        {
            string name = (string)data["name"];
            string path = "Assets/Prefabs/Day2/Props/" + name.Replace(' ', '_') + ".prefab";
            string backup = Folder + "before/" + path;
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            if (!File.Exists(backup)) File.Copy(path, backup);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var box = root.GetComponent<BoxCollider2D>();
                if (box == null || root.GetComponents<BoxCollider2D>().Length != 1)
                    throw new InvalidOperationException("Unexpected collider on " + name);
                float width = ((float?)data["collision_width"] ?? (float)data["width"]) / 64f;
                float height = ((float)data["top"] - (float)data["base"]) / 64f;
                string previous = EditorJsonUtility.ToJson(box);
                box.enabled = true;
                box.isTrigger = false;
                box.usedByEffector = false;
                box.size = new Vector2(width, height);
                box.offset = new Vector2(width * 0.5f, height * 0.5f);
                // Keep the existing component/GUID graph intact; it no longer
                // participates in collision. Newly built props have no effector.
                var effector = root.GetComponent<PlatformEffector2D>();
                if (effector != null) effector.enabled = false;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                changes.Add(new { name, path, before = previous, width, height });
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        Physics2D.SyncTransforms();
        var after = Snapshot(SceneTransforms());
        var unexpected = before.Where(p => !after.TryGetValue(p.Key, out var value) || p.Value != value).Select(p => p.Key).ToArray();
        if (unexpected.Length != 0) throw new InvalidOperationException("Non-collision scene data changed: " + string.Join(",", unexpected));
        // Do not resave the user's scene: inherited collider changes are stored
        // in the thirteen source prefabs, preserving all existing scene overrides.
        var report = new { count = changes.Count, unchangedSceneComponents = before.Count,
            sceneDirty = scene.isDirty, changes };
        string json = JsonConvert.SerializeObject(report, Formatting.Indented);
        File.WriteAllText(Folder + "changes.json", json);
        return json;
    }
}
