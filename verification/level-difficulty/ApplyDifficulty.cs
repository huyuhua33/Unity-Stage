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

public static class ApplyDifficulty
{
    private static readonly Dictionary<string, float> GlassWidths = new Dictionary<string, float>
    {
        { "Glass 0200", 1.7f }, { "Glass 0440", 1.85f }, { "Glass 0720", 2f },
        { "Glass 0960", 2.1f }
    };
    private static readonly Dictionary<string, float> CartonTops = new Dictionary<string, float>
    {
        { "Carton 01", 1.875f }, { "Carton 03", 3.125f }, { "Carton 05", 4.375f },
        { "Carton 07", 5f }, { "Carton 08", 5f }
    };
    private static readonly Dictionary<string, float> WireWidths = new Dictionary<string, float>
    {
        { "Training Wire", 2f }, { "Raised Short Wire", 2.1f }, { "East Street Wire", 2.15f }
    };

    private static void Record(UnityEngine.Object item)
    {
        EditorUtility.SetDirty(item);
        PrefabUtility.RecordPrefabInstancePropertyModifications(item);
    }

    private static void Width(BoxCollider2D box, float target)
    {
        // Transform the complete obstacle, so the damage area and visible artwork stay aligned.
        float width = box.size.x * Mathf.Abs(box.transform.lossyScale.x);
        Vector3 center = box.transform.TransformPoint(box.offset);
        Vector3 scale = box.transform.localScale;
        scale.x *= target / width;
        box.transform.localScale = scale;
        box.transform.position += center - box.transform.TransformPoint(box.offset);
        Record(box.transform);
        Physics2D.SyncTransforms();
    }

    public static string Apply()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode first.");
        var initial = EditorSceneManager.GetSceneManagerSetup();
        if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new Exception("Current scene has unsaved changes.");
        var changes = new List<object>();
        try
        {
            foreach (string day in new[] { "Day1", "Day2" })
            {
                string path = "Assets/Scenes/" + day + ".unity";
                string backup = "verification/level-difficulty/before/" + day + ".unity";
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                if (!File.Exists(backup)) File.Copy(path, backup);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var boxes = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BoxCollider2D>(true)).ToArray();
                foreach (var box in boxes)
                {
                    if (day == "Day1" && GlassWidths.TryGetValue(box.name, out float glassWidth))
                    {
                        Width(box, glassWidth);
                        changes.Add(new { day, name = box.name, width = glassWidth });
                    }
                    if (day == "Day1" && box.gameObject.activeInHierarchy && CartonTops.TryGetValue(box.name, out float top))
                    {
                        float width = box.name == "Carton 07" || box.name == "Carton 08" ? 1.4f : 1.65f;
                        Width(box, width);
                        box.transform.position += Vector3.up * (top - box.bounds.max.y);
                        Record(box.transform);
                        var breakaway = box.GetComponent<StageBreakaway>();
                        var settings = new SerializedObject(breakaway);
                        settings.FindProperty("warningSeconds").floatValue = 0.55f;
                        settings.ApplyModifiedPropertiesWithoutUndo();
                        Record(breakaway);
                        changes.Add(new { day, name = box.name, width, top, warningSeconds = 0.55f });
                    }
                    if (day == "Day2" && WireWidths.TryGetValue(box.name, out float wireWidth))
                    {
                        Width(box, wireWidth);
                        changes.Add(new { day, name = box.name, width = wireWidth });
                    }
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            string json = JsonConvert.SerializeObject(changes, Formatting.Indented);
            File.WriteAllText("verification/level-difficulty/changes.json", json);
            return json;
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(initial); }
    }
}
