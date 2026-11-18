using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

// Run with Unity Pipeline's script run. This only replaces the seven transparent
// surface sprites; their transforms, colliders and stage event wiring stay authored.
public static class RepairStageMap
{
    private const string ScenePath = "Assets/Scenes/StageOne.unity";
    private const string SurfacePath = "Assets/Art/StageOne/Terrain/OfficeSurfaces.png";
    private const string Original = "verification/stage-one-update-20261114/before/Assets/Art/StageOne/Background/前景通道開.png";
    private static readonly Dictionary<string, Rect> Surfaces = new Dictionary<string, Rect>
    {
        { "Office Entry", new Rect(0, 40, 200, 40) },
        { "Office Floor 02", new Rect(320, 40, 120, 40) },
        { "Office Floor 03", new Rect(640, 40, 80, 40) },
        { "Raised Pedestal", new Rect(920, 40, 40, 120) },
        { "Office Landing", new Rect(1160, 40, 280, 40) },
        { "Between Walkways", new Rect(3040, 40, 40, 40) },
        { "Stairwell Approach", new Rect(3560, 40, 520, 40) }
    };

    public static string Apply()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before repairing the map.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || scene.isDirty)
            throw new InvalidOperationException("Open the saved StageOne scene before repairing its map.");

        string backup = "verification/stage-one-repair/before/StageOne.unity";
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        if (!File.Exists(backup)) File.Copy(ScenePath, backup);
        if (!AssetDatabase.IsValidFolder("Assets/Art/StageOne/Terrain"))
            AssetDatabase.CreateFolder("Assets/Art/StageOne", "Terrain");
        if (!File.Exists(SurfacePath)) File.Copy(Original, SurfacePath);
        AssetDatabase.ImportAsset(SurfacePath, ImportAssetOptions.ForceSynchronousImport);

        var importer = (TextureImporter)AssetImporter.GetAtPath(SurfacePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 64f;
        importer.maxTextureSize = 8192;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var textureSettings = new TextureImporterSettings();
        importer.ReadTextureSettings(textureSettings);
        textureSettings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(textureSettings);
        var factories = new SpriteDataProviderFactories();
        factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
        if (provider == null) throw new InvalidOperationException("Terrain importer has no sprite data provider.");
        provider.InitSpriteEditorDataProvider();
        var edit = provider.GetDataProvider<ISpriteFrameEditCapability>();
        if (edit == null || !edit.GetEditCapability().HasCapability(EEditCapability.CreateAndDeleteSprite) ||
            !edit.GetEditCapability().HasCapability(EEditCapability.EditSpriteRect))
            throw new InvalidOperationException("Terrain importer cannot create and edit sprite slices.");
        // This new atlas owns only the recovered surface slices; discard its
        // automatically generated, unused initial slices while retaining our IDs.
        var rects = provider.GetSpriteRects().Where(r => Surfaces.ContainsKey(r.name)).ToList();
        foreach (var surface in Surfaces)
        {
            var rect = rects.FirstOrDefault(r => r.name == surface.Key);
            if (rect == null)
            {
                rect = new SpriteRect { name = surface.Key, spriteID = GUID.Generate() };
                rects.Add(rect);
            }
            rect.rect = surface.Value;
            rect.alignment = SpriteAlignment.Center;
            rect.pivot = Vector2.one * 0.5f;
        }
        provider.SetSpriteRects(rects.ToArray());
        var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (names == null) throw new InvalidOperationException("Terrain importer cannot preserve sprite IDs.");
        names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        provider.Apply();
        importer.SaveAndReimport();

        var imported = AssetDatabase.LoadAllAssetsAtPath(SurfacePath).OfType<Sprite>().ToDictionary(s => s.name);
        var terrain = GameObject.Find("Terrain Sections (40 px Grid)");
        foreach (var surface in Surfaces)
        {
            var target = terrain.transform.Find(surface.Key).GetComponent<SpriteRenderer>();
            Undo.RecordObject(target, "Restore Stage One visible terrain");
            target.sprite = imported[surface.Key];
            EditorUtility.SetDirty(target);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return Audit();
    }

    public static string Audit()
    {
        var scene = SceneManager.GetActiveScene();
        var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
        var errors = new List<string>();
        foreach (var go in objects)
        {
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0) errors.Add("Missing script: " + go.name);
            foreach (var component in go.GetComponents<Component>())
            {
                if (component == null) continue;
                var serialized = new SerializedObject(component);
                var field = serialized.GetIterator();
                while (field.Next(true))
                    if (field.propertyType == SerializedPropertyType.ObjectReference && field.objectReferenceValue == null && field.objectReferenceEntityIdValue != default)
                        errors.Add("Missing reference: " + go.name + "." + field.propertyPath);
            }
        }
        var source = new Texture2D(2, 2);
        try
        {
            source.LoadImage(File.ReadAllBytes(SurfacePath));
            foreach (var surface in Surfaces)
            {
                var renderer = objects.Single(g => g.name == surface.Key).GetComponent<SpriteRenderer>();
                if (renderer.sprite == null || AssetDatabase.GetAssetPath(renderer.sprite) != SurfacePath)
                    errors.Add("Surface is not using the recovered atlas: " + surface.Key);
                var rect = surface.Value;
                var pixels = source.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                float coverage = (float)pixels.Count(p => p.a > 0.1f) / pixels.Length;
                if (coverage < 0.95f) errors.Add("Transparent surface: " + surface.Key + " coverage=" + coverage);
                var collider = renderer.GetComponent<BoxCollider2D>();
                if (collider == null || !collider.enabled) errors.Add("Missing collision: " + surface.Key);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(source); }
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
        string result = "PASS: Seven terrain surfaces are visible, retain their collision, and all scene object references resolve.";
        File.WriteAllText("verification/stage-one-repair/map-audit.txt", result);
        return result;
    }
}
