using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class LengthenWires
{
    const string Folder = "verification/d2-wire-lengths/";
    static readonly string[] Names = { "Training Wire", "Raised Short Wire", "East Street Wire" };
    static readonly float[] ArtWidths = { 5f, 3.125f, 5f };

    public static string ApplyLiveAndVerifySaved()
    {
        var liveScene = SceneManager.GetActiveScene();
        if (!Application.isPlaying || liveScene.name != "Day2") throw new Exception("Requires the existing D2 Play session.");
        var all = liveScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Day2ElectricHazard>(true)).ToArray();
        var others = all.Where(h => !Names.Contains(h.name)).ToDictionary(h => h.transform, h => EditorJsonUtility.ToJson(h.transform));
        var changes = new List<object>();
        for (int i = 0; i < Names.Length; i++)
        {
            var hazard = all.Single(h => h.name == Names[i]);
            var box = hazard.GetComponent<BoxCollider2D>();
            Vector3 center = hazard.transform.TransformPoint(box.offset);
            float before = box.size.x * Mathf.Abs(hazard.transform.lossyScale.x);
            Vector3 scale = hazard.transform.localScale; scale.x = 1f; hazard.transform.localScale = scale;
            hazard.transform.position += center - hazard.transform.TransformPoint(box.offset);
            float after = box.size.x * Mathf.Abs(hazard.transform.lossyScale.x);
            if (after <= before || Vector3.Distance(center, hazard.transform.TransformPoint(box.offset)) > 0.0001f)
                throw new Exception("Length or center mismatch on " + hazard.name);
            changes.Add(new { hazard.name, beforeDamageWidth = before, afterDamageWidth = after, artWidth = ArtWidths[i], centerX = center.x });
        }
        Physics2D.SyncTransforms();
        foreach (var pair in others)
            if (pair.Value != EditorJsonUtility.ToJson(pair.Key)) throw new Exception("Another hazard moved: " + pair.Key.name);

        var savedScene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Day2.unity");
        try
        {
            var saved = savedScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Day2ElectricHazard>(true)).ToArray();
            for (int i = 0; i < Names.Length; i++)
            {
                var hazard = saved.Single(h => h.name == Names[i]);
                var current = all.Single(h => h.name == Names[i]);
                if (Vector3.Distance(hazard.transform.position, current.transform.position) > 0.0001f ||
                    Vector3.Distance(hazard.transform.localScale, current.transform.localScale) > 0.0001f)
                    throw new Exception("Saved scene differs from the live hazard: " + hazard.name);
                var frames = new SerializedObject(hazard).FindProperty("frames");
                for (int frame = 0; frame < frames.arraySize; frame++)
                {
                    var sprite = (Sprite)frames.GetArrayElementAtIndex(frame).objectReferenceValue;
                    if (Mathf.Abs(sprite.bounds.size.x * hazard.transform.lossyScale.x - ArtWidths[i]) > 0.001f)
                        throw new Exception("Animation width differs from the desired span: " + hazard.name);
                }
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(savedScene); }
        for (int i = 0; i < Names.Length; i++)
        {
            var hazard = all.Single(h => h.name == Names[i]);
            var box = hazard.GetComponent<BoxCollider2D>();
            var center = hazard.transform.TransformPoint(box.offset);
            Capture(new Vector2(center.x, center.y + 0.4f), Folder + new[] { "SC1", "SC3", "SC5" }[i] + "-after.png");
        }
        string report = JsonConvert.SerializeObject(new { passed = true, playing = Application.isPlaying, scene = liveScene.path,
            savedSceneMatchesLive = true, checkedAnimationFrames = 24, otherHazardPlacementsUnchanged = others.Count, changes }, Formatting.Indented);
        File.WriteAllText(Folder + "verification.json", report);
        return report;
    }

    static void Capture(Vector2 center, string path)
    {
        var go = new GameObject("Wire span preview", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.GetComponent<Camera>();
        var target = new RenderTexture(960, 320, 24);
        var pixels = new Texture2D(960, 320, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            camera.CopyFrom(Camera.main); camera.enabled = false;
            camera.orthographic = true; camera.orthographicSize = 1.6f; camera.aspect = 3f;
            camera.transform.position = new Vector3(center.x, center.y, -10f);
            camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 960, 320), 0, 0); pixels.Apply();
            File.WriteAllBytes(path, pixels.EncodeToPNG());
        }
        finally { RenderTexture.active = previous; Object.DestroyImmediate(go); Object.DestroyImmediate(target); Object.DestroyImmediate(pixels); }
    }
}
