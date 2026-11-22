using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FinishDifficulty
{
    public static string VerifyBuilder()
    {
        if (EditorApplication.isPlaying) throw new Exception("Run in Edit Mode.");
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Short-wire builder verification");
        SceneManager.MoveGameObjectToScene(root, scene);
        var layout = JObject.Parse(File.ReadAllText("Assets/Settings/Day2/Layout.json"));
        var method = typeof(OverMyDeadBody.Editor.Day2Builder).GetMethod("PlaceHazard", BindingFlags.NonPublic | BindingFlags.Static);
        var checks = new System.Collections.Generic.List<object>();
        try
        {
            foreach (var expected in new[] { (name: "Training Wire", width: 2f), (name: "Raised Short Wire", width: 2.1f), (name: "East Street Wire", width: 2.15f) })
            {
                var data = layout["hazards"].OfType<JObject>().Single(h => (string)h["name"] == expected.name);
                method.Invoke(null, new object[] { data, root.transform, 0f });
                var box = root.GetComponentsInChildren<BoxCollider2D>(true).Single(c => c.name == expected.name);
                float width = box.size.x * box.transform.lossyScale.x;
                if (Mathf.Abs(width - expected.width) > 0.001f) throw new Exception("Builder width mismatch: " + expected.name);
                checks.Add(new { expected.name, width });
            }
            string json = JsonConvert.SerializeObject(new { passed = true, checks }, Formatting.Indented);
            File.WriteAllText("verification/level-difficulty/builder-verification.json", json);
            return json;
        }
        finally { UnityEngine.Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); }
    }

    public static string RestoreTunnelGlass()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode first.");
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Day1.unity", OpenSceneMode.Single);
        var original = JArray.Parse(File.ReadAllText("verification/level-difficulty/before-audit.json"))
            .Single(d => (string)d["day"] == "Day1")["obstacles"].Single(o => ((string)o["path"]).EndsWith("/Glass 3120"));
        var box = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BoxCollider2D>(true)).Single(c => c.name == "Glass 3120");
        // Restore only the one experimental tunnel change; preserve its authored conveyor/ability encounter.
        box.transform.localScale = new Vector3((float)original["scaleX"], (float)original["scaleY"], box.transform.localScale.z);
        box.transform.position = new Vector3((float)original["position"][0], (float)original["position"][1], box.transform.position.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(box.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "Restored conveyor-section glass to its pre-task dimensions.";
    }

    private static void Capture(string day, float x, string name)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/" + day + ".unity", OpenSceneMode.Single);
        var camera = Camera.main;
        Vector3 position = camera.transform.position;
        RenderTexture previous = RenderTexture.active, target = camera.targetTexture;
        var texture = new RenderTexture(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.transform.position = new Vector3(x, 5.625f, -10f);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes("verification/level-difficulty/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = target;
            camera.transform.position = position;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    public static string Screenshots()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode first.");
        var initial = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            Capture("Day1", 10f, "after-day1-glass");
            Capture("Day1", 30f, "after-day1-cartons");
            Capture("Day2", 10f, "after-day2-training");
            return "Saved three after screenshots.";
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(initial); }
    }
}
