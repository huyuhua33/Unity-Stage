using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class InspectDay1
{
    public static string Run()
    {
        const string folder = "verification/day1-reference/";
        Directory.CreateDirectory(folder);
        var scene = SceneManager.GetActiveScene();
        var rows = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => new
        {
            path = PathOf(t), active = t.gameObject.activeSelf,
            pos = t.position.ToString("F5"), scale = t.lossyScale.ToString("F5"),
            components = t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name).ToArray(),
            sprites = t.GetComponents<SpriteRenderer>().Select(s => new
            {
                asset = AssetDatabase.GetAssetPath(s.sprite), sprite = s.sprite == null ? "" : s.sprite.name,
                rect = s.sprite == null ? "" : s.sprite.rect.ToString(), s.sortingOrder,
                bounds = s.bounds.ToString("F4")
            }).ToArray(),
            colliders = t.GetComponents<Collider2D>().Select(c => new
            {
                c.enabled, c.isTrigger, offset = c.offset.ToString("F5"),
                size = c is BoxCollider2D b ? b.size.ToString("F5") : "",
                bounds = c.bounds.ToString("F4")
            }).ToArray(),
            scripts = t.GetComponents<MonoBehaviour>().Where(c => c != null && c.GetType().Namespace != null && c.GetType().Namespace.StartsWith("OverMyDeadBody")).Select(c => new { type = c.GetType().Name, settings = EditorJsonUtility.ToJson(c) }).ToArray()
        }).ToArray();
        File.WriteAllText(folder + "scene-before.json", JsonConvert.SerializeObject(rows, Formatting.Indented));
        Capture(folder + "before.png");
        return "Saved scene inventory and full-level camera render: " + rows.Length + " objects.";
    }

    public static string CaptureAfter()
    {
        Capture("verification/day1-reference/after.png");
        return "Saved updated overview.";
    }

    public static async Task<string> CaptureFinal()
    {
        var input = Object.FindAnyObjectByType<PlatformerInput>();
        ((IObserver<UniRx.Unit>)input.RestartPressed).OnNext(UniRx.Unit.Default);
        await Task.Delay(250);
        Capture("verification/day1-reference/after.png");
        return "Saved verified Day1 overview.";
    }

    public static void Capture(string path)
    {
        var go = new GameObject("Day1 Reference Preview", typeof(Camera));
        var camera = go.GetComponent<Camera>();
        var texture = new RenderTexture(5120, 720, 24);
        var pixels = new Texture2D(5120, 720, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            camera.CopyFrom(Camera.main);
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 5.625f;
            camera.aspect = 5120f / 720f;
            camera.transform.position = new Vector3(40f, 5.625f, -10f);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0, 0, 5120, 720), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(path, pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(go);
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
