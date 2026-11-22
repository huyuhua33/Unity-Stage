using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class InspectD2Walls
{
    public const string Folder = "verification/d2-solid-walls/";
    public static string Run()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Inspect from a saved Edit scene.");
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Day2.unity");
        Directory.CreateDirectory(Folder + "before");
        if (!File.Exists(Folder + "before/Day2.unity")) File.Copy(scene.path, Folder + "before/Day2.unity");
        var rows = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Collider2D>(true))
            .Where(c => !c.isTrigger).Select(c => new {
                path = PathOf(c.transform), c.enabled, active = c.gameObject.activeInHierarchy,
                type = c.GetType().Name, pos = c.transform.position.ToString("F4"),
                size = c is BoxCollider2D b ? b.size.ToString("F4") : "", offset = c.offset.ToString("F4"),
                bounds = c.bounds.ToString("F4"), c.usedByEffector,
                sprite = c.GetComponentInChildren<SpriteRenderer>(true)?.sprite?.name
            }).ToArray();
        File.WriteAllText(Folder + "before-colliders.json", JsonConvert.SerializeObject(rows, Formatting.Indented));
        Capture(Folder + "before.png");
        return JsonConvert.SerializeObject(rows);
    }
    public static void Capture(string path)
    {
        var go = new GameObject("D2 Walls Preview", typeof(Camera));
        var camera = go.GetComponent<Camera>();
        var target = new RenderTexture(5120, 360, 24);
        var pixels = new Texture2D(5120, 360, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try {
            camera.CopyFrom(Camera.main);
            camera.enabled = false; camera.orthographic = true;
            camera.orthographicSize = 5.625f; camera.aspect = 5120f / 360f;
            camera.transform.position = new Vector3(80f, 5.625f, -10f);
            camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 5120, 360), 0, 0); pixels.Apply();
            File.WriteAllBytes(path, pixels.EncodeToPNG());
        } finally {
            RenderTexture.active = previous; Object.DestroyImmediate(go);
            Object.DestroyImmediate(target); Object.DestroyImmediate(pixels);
        }
    }
    public static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
