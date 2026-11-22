using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ApplyReferenceLimits
{
    public static string Run()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != "Assets/Scenes/Day2.unity" || scene.isDirty)
            throw new Exception("Requires the saved D2 Edit scene.");
        var layout = JObject.Parse(File.ReadAllText("Assets/Settings/Day2/Layout.json"));
        var placements = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .ToDictionary(t => t, t => Placement(t));
        int count = 0;
        foreach (var data in layout["ceiling_walls"].Children<JObject>())
        {
            string path = $"Assets/Prefabs/Day2/Rooms/Street {(int)data["room"] + 1:00}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var parent = root.transform.Find("Terrain");
                if (parent == null) throw new Exception("Missing terrain parent in " + path);
                string name = (string)data["name"];
                var wall = parent.Find(name)?.gameObject;
                if (wall == null) { wall = new GameObject(name); wall.transform.SetParent(parent, false); }
                float width = (float)data["width"] / 64f;
                float height = ((float)data["top"] - (float)data["bottom"]) / 64f;
                wall.transform.localPosition = new Vector2(((float)data["x"] - (int)data["room"] * 1280f) / 64f, (float)data["bottom"] / 64f);
                var box = wall.GetComponent<BoxCollider2D>();
                if (box == null) box = wall.AddComponent<BoxCollider2D>();
                box.size = new Vector2(width, height); box.offset = new Vector2(width / 2f, height / 2f);
                box.enabled = true; box.isTrigger = false; box.usedByEffector = false;
                PrefabUtility.SaveAsPrefabAsset(root, path); count++;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        string cabinetPath = "Assets/Prefabs/Day2/Props/West_Cabinet.prefab";
        var cabinet = PrefabUtility.LoadPrefabContents(cabinetPath);
        try
        {
            var box = cabinet.GetComponent<BoxCollider2D>();
            float width = (float)layout["props"].Children<JObject>().Single(p => (string)p["name"] == "West Cabinet")["collision_width"] / 64f;
            box.size = new Vector2(width, box.size.y); box.offset = new Vector2(width / 2f, box.offset.y);
            PrefabUtility.SaveAsPrefabAsset(cabinet, cabinetPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(cabinet); }
        AssetDatabase.SaveAssets(); Physics2D.SyncTransforms();
        foreach (var pair in placements)
            if (pair.Key == null || pair.Value != Placement(pair.Key))
                throw new Exception("An existing placed object changed: " + pair.Key?.name);
        if (scene.isDirty) throw new Exception("Unexpected scene overrides were introduced.");
        string report = JsonConvert.SerializeObject(new { addedCeilingWalls = count, westCabinetWidth = 6.875f, unchangedPlacements = placements.Count, sceneDirty = scene.isDirty }, Formatting.Indented);
        File.WriteAllText("verification/d2-reference-limits/changes.json", report);
        return report;
    }
    static string Placement(Transform t) => t.position.ToString("R") + "|" + t.rotation.ToString("R") + "|" + t.localScale.ToString("R");
}
