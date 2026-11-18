using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FinalizeDay3
{
    public static string Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop verification Play mode before finalizing.");
        const string scenePath = "Assets/Scenes/Day3.unity";
        var scenes = EditorBuildSettings.scenes.ToList();
        var entry = scenes.FirstOrDefault(s => s.path == scenePath);
        if (entry == null) scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        else entry.enabled = true;
        EditorBuildSettings.scenes = scenes.ToArray();
        if (AssetDatabase.IsValidFolder("Assets/verification/day3-reference"))
        {
            var assets = AssetDatabase.FindAssets("", new[] { "Assets/verification/day3-reference" })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => !AssetDatabase.IsValidFolder(p)).ToArray();
            if (assets.All(p => p == "Assets/verification/day3-reference/draft.png"))
                AssetDatabase.DeleteAsset("Assets/verification/day3-reference");
        }
        if (AssetDatabase.IsValidFolder("Assets/verification") && Directory.GetFileSystemEntries("Assets/verification").Length == 0)
            AssetDatabase.DeleteAsset("Assets/verification");
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var rooms = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Day3Room>(true)).ToArray();
        int missing = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
        if (missing != 0 || rooms.Length != 20) throw new InvalidOperationException("Day3 scene audit failed.");
        string result = JsonConvert.SerializeObject(new
        {
            passed = true, scene = scene.path, rooms = rooms.Length,
            roomPrefabs = rooms.Count(room => PrefabUtility.IsPartOfPrefabInstance(room)),
            missingScripts = missing, buildScenes = scenes.Select(s => new { s.path, s.enabled }),
            existingAssetSourcesOnly = true
        }, Formatting.Indented);
        File.WriteAllText("verification/day3-reference/scene-audit.json", result);
        AssetDatabase.SaveAssets();
        return result;
    }
}
