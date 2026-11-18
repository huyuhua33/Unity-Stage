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
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

public static class RepairServiceFloor
{
    private const string Folder = "verification/d1-floor/";
    private const string Atlas = "Assets/Art/StageOne/Terrain/OfficeSurfaces.png";
    private const string Prefab = "Assets/Prefabs/StageOne/Terrain/Service Landing.prefab";
    private const string FloorName = "Service Landing Floor";
    private static readonly Rect FloorRect = new Rect(2600, 40, 120, 40);

    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }

    private static string SpriteId(Sprite sprite)
    {
        Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id), "Sprite has no persistent asset ID: " + sprite.name);
        return guid + ":" + id;
    }

    private static object Collision(BoxCollider2D box) => new { size = box.size.ToString("F5"), offset = box.offset.ToString("F5"), box.enabled, box.isTrigger };

    public static string Revert()
    {
        Require(!EditorApplication.isPlaying, "Stop Play mode before restoring the original floor.");
        Require(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, "Preserve any unsaved scene edits before restoring assets.");
        string oldPrefab = Folder + "before/" + Path.GetFileName(Prefab);
        string oldMeta = Folder + "before/" + Path.GetFileName(Atlas + ".meta");
        Require(File.Exists(oldPrefab) && File.Exists(oldMeta), "Original asset snapshots are missing.");
        // Exact backup restoration, not regenerated sprite metadata or a Git reset.
        AssetDatabase.StartAssetEditing();
        try
        {
            File.Copy(oldPrefab, Prefab, true);
            File.Copy(oldMeta, Atlas + ".meta", true);
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.ImportAsset(Atlas, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(Prefab, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        Require(File.ReadAllBytes(Prefab).SequenceEqual(File.ReadAllBytes(oldPrefab)), "Prefab does not match its original snapshot.");
        Require(File.ReadAllBytes(Atlas + ".meta").SequenceEqual(File.ReadAllBytes(oldMeta)), "Sprite metadata does not match its original snapshot.");
        var sprites = AssetDatabase.LoadAllAssetsAtPath(Atlas).OfType<Sprite>().ToArray();
        Require(sprites.Length == 7 && sprites.All(s => s.name != FloorName), "Added floor slice was not removed.");
        var service = GameObject.Find("Service Landing");
        Require(service.transform.Find("Restored Floor") == null && service.GetComponents<BoxCollider2D>().Length == 3, "Scene did not restore the original Service Landing.");
        string result = JsonConvert.SerializeObject(new { reverted = true, prefabMatchesOriginal = true, spriteMetadataMatchesOriginal = true, originalSpriteCount = sprites.Length });
        File.WriteAllText(Folder + "reverted.json", result);
        return result;
    }

    public static string Apply()
    {
        Require(!EditorApplication.isPlaying, "Stop Play mode before repairing the floor.");
        Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == "Assets/Scenes/Day1.unity" && !UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, "Open the saved Day1 scene first.");
        var importer = (TextureImporter)AssetImporter.GetAtPath(Atlas);
        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        Require(provider != null, "Sprite importer data provider is unavailable.");
        provider.InitSpriteEditorDataProvider();
        var edit = provider.GetDataProvider<ISpriteFrameEditCapability>();
        Require(edit != null, "Sprite importer does not expose edit capabilities.");
        var capability = edit.GetEditCapability();
        foreach (var required in new[] { EEditCapability.CreateAndDeleteSprite, EEditCapability.EditSpriteRect, EEditCapability.EditSpriteName, EEditCapability.EditPivot })
            Require(capability.HasCapability(required), "Importer does not support " + required + ". Repair aborted.");
        var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        Require(names != null, "Sprite name/file ID provider is unavailable.");
        var previous = AssetDatabase.LoadAllAssetsAtPath(Atlas).OfType<Sprite>().ToDictionary(s => s.name, SpriteId);
        var rects = provider.GetSpriteRects().ToList();
        var slicesBefore = rects.ToDictionary(r => r.name, r => new { r.spriteID, r.rect, r.pivot });
        Directory.CreateDirectory(Folder + "before");
        foreach (string path in new[] { Atlas + ".meta", Prefab })
        {
            string backup = Folder + "before/" + Path.GetFileName(path);
            if (!File.Exists(backup)) File.Copy(path, backup);
        }
        if (rects.All(r => r.name != FloorName))
        {
            var floor = new SpriteRect { name = FloorName, rect = FloorRect, alignment = SpriteAlignment.Center, pivot = Vector2.one * 0.5f, spriteID = GUID.Generate() };
            rects.Add(floor);
            var pairs = names.GetNameFileIdPairs().ToList();
            pairs.Add(new SpriteNameFileIdPair(floor.name, floor.spriteID));
            names.SetNameFileIdPairs(pairs);
            provider.SetSpriteRects(rects.ToArray());
            provider.Apply();
            importer.SaveAndReimport();
        }
        var sprites = AssetDatabase.LoadAllAssetsAtPath(Atlas).OfType<Sprite>().ToDictionary(s => s.name);
        foreach (var old in previous) Require(SpriteId(sprites[old.Key]) == old.Value, "Existing sprite ID changed: " + old.Key);
        provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        foreach (var rect in provider.GetSpriteRects().Where(r => slicesBefore.ContainsKey(r.name)))
        {
            var old = slicesBefore[rect.name];
            Require(rect.spriteID == old.spriteID && rect.rect == old.rect && rect.pivot == old.pivot, "Existing sprite slice changed: " + rect.name);
        }

        var root = PrefabUtility.LoadPrefabContents(Prefab);
        string collisionBefore = JsonConvert.SerializeObject(root.GetComponents<BoxCollider2D>().Select(Collision));
        try
        {
            var floor = root.transform.Find("Restored Floor");
            if (floor == null)
            {
                var go = new GameObject("Restored Floor", typeof(SpriteRenderer));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, root.scene);
                floor = go.transform;
                floor.SetParent(root.transform, false);
            }
            floor.localPosition = new Vector3(1.875f, -1.875f, 0f);
            floor.localRotation = Quaternion.identity;
            floor.localScale = Vector3.one;
            var renderer = floor.GetComponent<SpriteRenderer>();
            var original = root.GetComponent<SpriteRenderer>();
            renderer.sprite = sprites[FloorName];
            renderer.sharedMaterial = original.sharedMaterial;
            renderer.sortingLayerID = original.sortingLayerID;
            renderer.sortingOrder = original.sortingOrder + 1;
            Require(!floor.GetComponents<Collider2D>().Any(), "Visual repair must not add collision.");
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        var saved = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        Require(JsonConvert.SerializeObject(saved.GetComponents<BoxCollider2D>().Select(Collision)) == collisionBefore, "Authored floor collision changed.");
        string result = Audit();
        File.WriteAllText(Folder + "repair-summary.json", JsonConvert.SerializeObject(new { passed = true, previousSpriteIdsPreserved = previous.Count, colliderCount = saved.GetComponents<BoxCollider2D>().Length, colliderValuesPreserved = true, slice = FloorRect.ToString(), result }, Formatting.Indented));
        return result;
    }

    public static string Audit()
    {
        var service = GameObject.Find("Service Landing");
        var visual = service.transform.Find("Restored Floor").GetComponent<SpriteRenderer>();
        var foot = service.GetComponents<BoxCollider2D>().Single(b => Mathf.Abs(b.offset.x - 1.875f) < 0.001f);
        Require(visual.sprite != null && AssetDatabase.GetAssetPath(visual.sprite) == Atlas, "Restored floor has no source art.");
        Require(Vector2.Distance(visual.bounds.center, foot.bounds.center) < 0.001f && Vector2.Distance(visual.bounds.size, foot.bounds.size) < 0.001f, "Floor art does not match the existing support.");
        var texture = new Texture2D(2, 2);
        float coverage;
        try
        {
            texture.LoadImage(File.ReadAllBytes(Atlas));
            Rect rect = visual.sprite.rect;
            var pixels = texture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
            coverage = pixels.Count(p => p.a > 0.1f) / (float)pixels.Length;
            Require(coverage > 0.95f, "Recovered floor is transparent.");
        }
        finally { Object.DestroyImmediate(texture); }
        Require(service.GetComponentsInChildren<Collider2D>(true).Length == 3, "Floor repair changed collider count.");
        string result = JsonConvert.SerializeObject(new { passed = true, coverage, center = visual.bounds.center.ToString(), size = visual.bounds.size.ToString(), colliderCount = 3 });
        File.WriteAllText(Folder + "asset-verification.json", result);
        return result;
    }

    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until)
        {
            Require(watch.Elapsed.TotalSeconds < seconds + 10, "Unity player loop stopped advancing.");
            await Task.Delay(10);
        }
    }

    public static async Task<string> Runtime()
    {
        Require(Application.isPlaying, "Run in Day1 Play mode.");
        var actor = Object.FindAnyObjectByType<CharacterAbilityController>();
        var body = actor.Body;
        var input = actor.GetComponent<PlayerInput>();
        var floor = GameObject.Find("Service Landing").transform.Find("Restored Floor").GetComponent<SpriteRenderer>();
        var checks = new List<string>();
        int begin = Time.frameCount;
        input.DeactivateInput();
        body.linearVelocity = Vector2.zero;
        actor.Motor.Respawn(new Vector2(41.5f, 2.7f));
        await Wait(0.6f);
        Require(actor.Motor.IsGrounded && Mathf.Abs(actor.Motor.Position.x - 41.5f) < 0.1f && actor.Motor.Position.y > 1.25f, "Player did not land on the visible service floor.");
        checks.Add("Real player lands on the repaired floor using the existing support collider.");
        Require(actor.TrySetGrade(1), "Drink denied while standing on the restored floor.");
        await Wait(3.2f);
        Require(actor.WorldGrade == 1 && actor.Motor.IsGrounded && floor.enabled && floor.gameObject.activeInHierarchy, "Drinking hides the restored floor or removes support.");
        checks.Add("Drunk world preserves the restored floor and player support.");
        Require(actor.TrySetGrade(0), "Sobering denied after the world settled.");
        await Wait(3.2f);
        Require(actor.WorldGrade == 0 && actor.Motor.IsGrounded && floor.gameObject.activeInHierarchy, "Sobering hides the restored floor or removes support.");
        checks.Add("Sober world preserves the restored floor and player support.");
        actor.Motor.Respawn(new Vector2(41.5f, 2.7f));
        await Wait(0.6f);
        Require(actor.Motor.IsGrounded && floor.gameObject.activeInHierarchy && actor.Grade == 0, "Respawn loses the repaired floor.");
        checks.Add("Respawn still lands on the repaired floor.");
        input.ActivateInput();
        string result = JsonConvert.SerializeObject(new { passed = true, startFrame = begin, endFrame = Time.frameCount, checks }, Formatting.Indented);
        File.WriteAllText(Folder + "play-verification.json", result);
        return result;
    }

    public static string Inspect()
    {
        Directory.CreateDirectory(Folder);
        var terrain = GameObject.Find("Terrain Sections (40 px Grid)");
        var textures = new Dictionary<string, Texture2D>();
        var report = new List<object>();
        try
        {
            foreach (var renderer in terrain.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.sprite == null) continue;
                string path = AssetDatabase.GetAssetPath(renderer.sprite);
                if (!textures.TryGetValue(path, out var texture))
                {
                    texture = new Texture2D(2, 2);
                    texture.LoadImage(File.ReadAllBytes(path));
                    textures.Add(path, texture);
                }
                foreach (var box in renderer.GetComponents<BoxCollider2D>())
                {
                    Vector2 min = box.offset - box.size * 0.5f;
                    int visible = 0, samples = 0;
                    for (int y = 0; y < 12; y++)
                    for (int x = 0; x < 48; x++)
                    {
                        Vector2 point = min + Vector2.Scale(box.size, new Vector2((x + 0.5f) / 48f, (y + 0.5f) / 12f));
                        Vector2 pixel = point * renderer.sprite.pixelsPerUnit + renderer.sprite.pivot;
                        if (pixel.x < 0 || pixel.y < 0 || pixel.x >= renderer.sprite.rect.width || pixel.y >= renderer.sprite.rect.height) continue;
                        int px = (int)(renderer.sprite.rect.x + pixel.x), py = (int)(renderer.sprite.rect.y + pixel.y);
                        if (texture.GetPixel(px, py).a > 0.1f) visible++;
                        samples++;
                    }
                    report.Add(new { renderer.name, path, box = box.offset.ToString(), center = box.transform.TransformPoint(box.offset).ToString(), size = box.size.ToString(), coverage = samples > 0 ? (float)visible / samples : -1f });
                }
            }
        }
        finally { foreach (var texture in textures.Values) Object.DestroyImmediate(texture); }
        string json = JsonConvert.SerializeObject(report, Formatting.Indented);
        File.WriteAllText(Folder + "terrain-inspection.json", json);
        return json;
    }

    public static string Capture()
    {
        Directory.CreateDirectory(Folder);
        var temporary = new GameObject("D1 floor inspection camera", typeof(Camera));
        RenderTexture previous = RenderTexture.active;
        RenderTexture target = RenderTexture.GetTemporary(1280, 600, 24);
        var pixels = new Texture2D(1280, 600, TextureFormat.RGBA32, false);
        try
        {
            var camera = temporary.GetComponent<Camera>();
            camera.CopyFrom(Camera.main);
            camera.orthographic = true;
            camera.orthographicSize = 4.6875f;
            camera.aspect = 1280f / 600f;
            camera.transform.position = new Vector3(48f, 4.6875f, -10f);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1280, 600), 0, 0);
            pixels.Apply();
            string path = Folder + (GameObject.Find("Service Landing").transform.Find("Restored Floor") == null ? "before.png" : "after.png");
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            return path;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(temporary);
        }
    }
}
