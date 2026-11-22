using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AdjustStairwell
{
    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Run in Edit Mode.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Day1.unity") throw new Exception("Open Day1 first.");
        Directory.CreateDirectory("verification/d1-stairwell/before");
        // Preserve both the previous disk file and all current unsaved authoring changes.
        const string savedBackup = "verification/d1-stairwell/before/Day1.previous-saved.unity";
        if (!File.Exists(savedBackup)) File.Copy(scene.path, savedBackup);
        if (scene.isDirty) EditorSceneManager.SaveScene(scene);
        const string currentBackup = "verification/d1-stairwell/before/Day1.unity";
        if (!File.Exists(currentBackup)) File.Copy(scene.path, currentBackup);
        var platform = UnityEngine.Object.FindObjectsByType<PlatformSurface2D>().Single(p => p.name == "Moving Platform");
        var box = platform.GetComponent<BoxCollider2D>();
        Physics2D.SyncTransforms();
        var settings = new SerializedObject(platform);
        var before = new { top = box.bounds.max.y, width = box.bounds.size.x,
            secondsPerLeg = settings.FindProperty("secondsPerLeg").floatValue, dwell = settings.FindProperty("dwellSeconds").floatValue };
        platform.transform.position += Vector3.up * (3.75f - box.bounds.max.y);
        Vector3 scale = platform.transform.localScale;
        scale.x *= 2.5f / box.bounds.size.x;
        platform.transform.localScale = scale;
        settings.FindProperty("secondsPerLeg").floatValue = 3f;
        settings.FindProperty("dwellSeconds").floatValue = 0.8f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(platform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(platform.transform);
        Physics2D.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string json = JsonConvert.SerializeObject(new { before, after = new { top = box.bounds.max.y, width = box.bounds.size.x, secondsPerLeg = 3f, dwell = 0.8f } }, Formatting.Indented);
        File.WriteAllText("verification/d1-stairwell/changes.json", json);
        return json;
    }
}
