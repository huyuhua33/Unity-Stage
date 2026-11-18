using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MigrateCameras
{
    private const string ControllerPath = "Assets/Scripts/Runtime/Cameras/RoomCameraController.cs";
    private const string StageCameraPath = "Assets/Prefabs/StageOne/Presentation/Stage Camera.prefab";
    private const string Output = "verification/shared-camera/";

    private static RoomCameraController Swap(Camera camera)
    {
        var old = camera.GetComponent<RoomCameraController>();
        if (old == null) return camera.gameObject.AddComponent<RoomCameraController>();
        if (old.GetType() == typeof(RoomCameraController)) return old;
        var serialized = new SerializedObject(old);
        serialized.FindProperty("m_Script").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MonoScript>(ControllerPath);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var current = camera.GetComponent<RoomCameraController>();
        if (current == null) throw new InvalidOperationException("Camera script remap did not produce the shared controller.");
        return current;
    }

    public static string Probe()
    {
        var root = PrefabUtility.LoadPrefabContents(StageCameraPath);
        try
        {
            var camera = root.GetComponent<Camera>();
            var controller = Swap(camera);
            controller.Configure(null, RoomCameraController.HorizontalFrames("Office", null, new Rect(0f, 0f, 80f, 11.25f)));
            return "Remapped preview camera: " + controller.GetType().Name + "; frames=" + controller.RoomCount;
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    public static string Apply()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before camera migration.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var report = new List<string>();
        var root = PrefabUtility.LoadPrefabContents(StageCameraPath);
        try
        {
            var controller = Swap(root.GetComponent<Camera>());
            controller.Configure(null, RoomCameraController.HorizontalFrames("Office", null, new Rect(0f, 0f, 80f, 11.25f)));
            EditorUtility.SetDirty(controller);
            PrefabUtility.SaveAsPrefabAsset(root, StageCameraPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        try
        {
            foreach (string path in Directory.GetFiles("Assets/Scenes", "*.unity").OrderBy(p => p))
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                var runner = objects.SelectMany(g => g.GetComponents<PlatformerMotor>()).FirstOrDefault();
                var day3Rooms = objects.SelectMany(g => g.GetComponents<Day3Room>()).ToArray();
                foreach (var camera in objects.SelectMany(g => g.GetComponents<Camera>()))
                {
                    var controller = Swap(camera);
                    if (scene.name == "Day3")
                    {
                        controller.Configure(runner.transform, day3Rooms.Select(room => new RoomCameraController.RoomFrame(room.id,
                            room.transform, new Rect(Vector2.zero, Day3Room.Size), room.at)).ToArray());
                    }
                    else if (scene.name == "StageOne")
                    {
                        var levelRoot = objects.First(g => g.name == "01 - Night Office").transform;
                        controller.Configure(runner.transform, RoomCameraController.HorizontalFrames("Office", levelRoot, new Rect(0f, 0f, 80f, 11.25f)));
                    }
                    else if (scene.name == "JumpPractice")
                    {
                        controller.Configure(runner.transform, new[] { new RoomCameraController.RoomFrame("Jump Practice", null,
                            new Rect(-10f, -5.625f, 20f, 11.25f), Vector2Int.zero) });
                    }
                    else
                    {
                        float height = camera.orthographicSize * 2f;
                        controller.ConfigureFixedFrame(camera.transform.position, new Vector2(height * 16f / 9f, height));
                    }
                    if (runner != null && runner.TryGetComponent<LevelProgressController>(out var progress))
                    {
                        var settings = new SerializedObject(progress);
                        settings.FindProperty("levelCamera").objectReferenceValue = controller;
                        settings.ApplyModifiedPropertiesWithoutUndo();
                        if (PrefabUtility.IsPartOfPrefabInstance(progress)) PrefabUtility.RecordPrefabInstancePropertyModifications(progress);
                    }
                    EditorUtility.SetDirty(controller);
                    if (PrefabUtility.IsPartOfPrefabInstance(controller)) PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
                    report.Add(scene.name + " | " + camera.name + " | " + controller.RoomCount + " frames | target=" + (controller.Target == null ? "fixed" : controller.Target.name));
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Cannot save " + path);
            }
            AssetDatabase.SaveAssets();
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        File.WriteAllLines(Output + "migration.txt", report);
        return string.Join("\n", report);
    }

    public static string Audit()
    {
        var errors = new List<string>();
        var lines = new List<string>();
        int count = 0;
        foreach (string path in Directory.GetFiles("Assets/Scenes", "*.unity").OrderBy(p => p))
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                foreach (var camera in objects.SelectMany(g => g.GetComponents<Camera>()))
                {
                    count++;
                    var controllers = camera.GetComponents<RoomCameraController>();
                    if (controllers.Length != 1 || controllers[0].GetType() != typeof(RoomCameraController))
                        errors.Add(scene.name + " does not use exactly one shared controller.");
                    else if (controllers[0].RoomCount == 0) errors.Add(scene.name + " has no camera frames.");
                    else lines.Add(scene.name + ": " + controllers[0].RoomCount + " frame(s), " + (controllers[0].Target == null ? "fixed" : "target=" + controllers[0].Target.name));
                }
                foreach (var progress in objects.SelectMany(g => g.GetComponents<LevelProgressController>()))
                {
                    var camera = new SerializedObject(progress).FindProperty("levelCamera").objectReferenceValue;
                    if (camera == null || camera.GetType() != typeof(RoomCameraController)) errors.Add(scene.name + " has a broken levelCamera binding.");
                }
                foreach (var go in objects)
                {
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0) errors.Add(scene.name + ": missing script on " + go.name);
                    foreach (var component in go.GetComponents<Component>().Where(c => c != null))
                    {
                        var p = new SerializedObject(component).GetIterator();
                        while (p.Next(true))
                            if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && p.objectReferenceEntityIdValue != default)
                                errors.Add(scene.name + ": missing reference " + go.name + "." + p.propertyPath);
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
        string result = "PASS: All " + count + " cameras use RoomCameraController; no missing scene scripts, references or level-bounds bindings.\n" + string.Join("\n", lines);
        File.WriteAllText(Output + "scene-audit.txt", result);
        return result;
    }
}
