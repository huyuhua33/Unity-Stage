using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InspectPrefabs
{
    public static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    public static string Run()
    {
        var scene = SceneManager.GetActiveScene();
        var lines = new List<string> { scene.path + " dirty=" + scene.isDirty };
        foreach (var go in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject))
        {
            if (go.transform.root.name != "01 - Night Office") continue;
            lines.Add(PathOf(go.transform) + " | " + string.Join(",", go.GetComponents<Component>().Select(c => c == null ? "MISSING" : c.GetType().Name)) +
                " | prefab=" + PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go));
            foreach (var component in go.GetComponents<MonoBehaviour>())
            {
                if (component == null) continue;
                var property = new SerializedObject(component).GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var target = property.objectReferenceValue;
                    if (target is Component c && !EditorUtility.IsPersistent(c)) lines.Add("  " + property.propertyPath + " -> " + PathOf(c.transform) + " (" + c.GetType().Name + ")");
                    if (target is GameObject g && !EditorUtility.IsPersistent(g)) lines.Add("  " + property.propertyPath + " -> " + PathOf(g.transform));
                }
            }
        }
        Directory.CreateDirectory("verification/stage-one-prefabs");
        File.WriteAllLines("verification/stage-one-prefabs/before-inventory.txt", lines);
        return string.Join("\n", lines);
    }
}
