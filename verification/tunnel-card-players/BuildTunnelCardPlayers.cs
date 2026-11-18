using System;
using System.IO;
using System.Linq;
using System.Reflection;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class BuildTunnelCardPlayers
{
    public const string PrefabPath = "Assets/Prefabs/NPCs/Tunnel Card Players.prefab";
    private const string AssemblyPath = "Assets/Prefabs/StageOne/Assemblies/Night Office.prefab";
    private const string ScenePath = "Assets/Scenes/StageOne.unity";
    private const string ArtRoot = "Assets/Art/StageOne/Characters/TunnelCardPlayers";

    public static string Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        Directory.CreateDirectory("verification/tunnel-card-players/before");
        Backup(AssemblyPath);
        Backup(ScenePath);
        var playing = ImportFrames("Assets/Import/角色/打牌的人", "Playing", "cards");
        var escape = ImportFrames("Assets/Import/角色/打牌的人跑走", "Escape", "escape");
        var preview = EditorSceneManager.NewPreviewScene();
        var npc = new GameObject("Tunnel Card Players");
        SceneManager.MoveGameObjectToScene(npc, preview);
        try
        {
            var visualObject = new GameObject("Visual", typeof(SpriteRenderer));
            SceneManager.MoveGameObjectToScene(visualObject, preview);
            visualObject.transform.SetParent(npc.transform, false);
            var visual = visualObject.GetComponent<SpriteRenderer>();
            visual.sprite = playing[0];
            visual.color = new Color(0.72f, 0.73f, 0.78f, 1f);
            visual.sortingOrder = 0;
            visual.sharedMaterial = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefabBuilderPath)
                .GetComponentInChildren<SpriteRenderer>().sharedMaterial;
            var encounter = npc.AddComponent<TunnelCardPlayers>();
            var so = new SerializedObject(encounter);
            so.FindProperty("visual").objectReferenceValue = visual;
            SetFrames(so.FindProperty("playingFrames"), playing);
            SetFrames(so.FindProperty("escapeFrames"), escape);
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(npc, PrefabPath);
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }

        var assembly = PrefabUtility.LoadPrefabContents(AssemblyPath);
        try
        {
            Transform gameplay = assembly.transform.Find("Gameplay Objects");
            var encounter = assembly.GetComponentInChildren<TunnelCardPlayers>(true);
            if (encounter == null)
                encounter = ((GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), gameplay)).GetComponent<TunnelCardPlayers>();
            encounter.transform.localPosition = new Vector3(52.5f, 4.375f, -0.1f);
            var cover = assembly.GetComponentsInChildren<Transform>(true)
                .Single(t => t.name == "Duct Cover (Closed)").gameObject;
            var so = new SerializedObject(encounter);
            so.FindProperty("closedTunnelCover").objectReferenceValue = cover;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(encounter);
            PrefabUtility.SaveAsPrefabAsset(assembly, AssemblyPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(assembly); }

        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        var progress = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LevelProgressController>(true)).Single();
        var placed = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TunnelCardPlayers>(true)).Single();
        var reset = (UnityEvent)typeof(LevelProgressController).GetField("onRespawn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(progress);
        if (!Enumerable.Range(0, reset.GetPersistentEventCount()).Any(i => reset.GetPersistentTarget(i) == placed && reset.GetPersistentMethodName(i) == "ResetEncounter"))
            UnityEventTools.AddPersistentListener(reset, placed.ResetEncounter);
        EditorUtility.SetDirty(progress);
        PrefabUtility.RecordPrefabInstancePropertyModifications(progress);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return "Placed one paired card-player encounter at (52.5, 4.375) in the StageOne tunnel; 8 playing frames at 180 ms, 8 escape frames at 80 ms, proximity and respawn reset wired.";
    }

    private const string NpcPrefabBuilderPath = "Assets/Prefabs/NPCs/Drunk.prefab";
    private static void Backup(string path)
    {
        string target = "verification/tunnel-card-players/before/" + Path.GetFileName(path);
        if (!File.Exists(target)) File.Copy(path, target);
    }
    private static Sprite[] ImportFrames(string source, string family, string prefix)
    {
        string directory = ArtRoot + "/" + family;
        Directory.CreateDirectory(directory);
        var result = new Sprite[8];
        for (int i = 0; i < result.Length; i++)
        {
            string path = $"{directory}/{prefix}_{i + 1}.png";
            File.Copy($"{source}/{prefix}_{i + 1}.png", path, true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 320f;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            // Both exports share the same floor, but escape has a taller padded canvas.
            settings.spritePivot = new Vector2(0.5f, 20f / (family == "Playing" ? 512f : 768f));
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            result[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (result[i] == null) throw new InvalidOperationException("Missing sprite: " + path);
        }
        return result;
    }
    private static void SetFrames(SerializedProperty property, Sprite[] frames)
    {
        property.arraySize = frames.Length;
        for (int i = 0; i < frames.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
    }
}
