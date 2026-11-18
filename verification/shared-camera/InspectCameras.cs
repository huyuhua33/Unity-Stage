using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class InspectCameras
{
    public static string Run()
    {
        var lines = new List<string>();
        Directory.CreateDirectory("verification/shared-camera");
        foreach (string path in Directory.GetFiles("Assets/Scenes", "*.unity").OrderBy(p => p))
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                foreach (var camera in objects.SelectMany(g => g.GetComponents<Camera>()))
                {
                    lines.Add(path + " | " + camera.name + " | position=" + camera.transform.position + " | size=" + camera.orthographicSize + " | orthographic=" + camera.orthographic + " | components=" + string.Join(",", camera.GetComponents<Component>().Select(c => c == null ? "MISSING" : c.GetType().Name)));
                    foreach (var behaviour in camera.GetComponents<MonoBehaviour>())
                    {
                        if (behaviour == null) continue;
                        var settings = new SerializedObject(behaviour);
                        foreach (string field in new[] { "target", "roomSize", "levelMin", "levelMax", "panSeconds", "smoothTime" })
                        {
                            var p = settings.FindProperty(field);
                            if (p == null) continue;
                            lines.Add("  " + field + "=" + (p.propertyType == SerializedPropertyType.ObjectReference ? p.objectReferenceValue?.name : p.propertyType == SerializedPropertyType.Vector2 ? p.vector2Value.ToString() : p.floatValue.ToString()));
                        }
                    }
                }
                var rooms = objects.SelectMany(g => g.GetComponents<OverMyDeadBody.Day3Room>()).ToArray();
                foreach (var room in rooms) lines.Add("  D3 room " + room.id + " cell=" + room.at + " origin=" + room.transform.position);
                foreach (var runner in objects.SelectMany(g => g.GetComponents<OverMyDeadBody.PlatformerMotor>())) lines.Add("  runner=" + runner.name + " at " + runner.transform.position);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        File.WriteAllLines("verification/shared-camera/before-inventory.txt", lines);
        return string.Join("\n", lines);
    }
}
