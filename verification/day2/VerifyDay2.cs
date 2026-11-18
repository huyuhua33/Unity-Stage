using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UniRx;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public static class VerifyDay2
{
    private const string Output = "verification/day2/";
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static T Read<T>(object owner, string field) => (T)owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(12);
    }
    private static GameObject[] Objects() => SceneManager.GetActiveScene().GetRootGameObjects()
        .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();

    public static string Audit()
    {
        var objects = Objects();
        Require(SceneManager.GetActiveScene().path == "Assets/Scenes/Day2.unity", "Open Day2 first.");
        var errors = new List<string>();
        foreach (var go in objects)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(go)) errors.Add("Not a Prefab instance: " + go.name);
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0) errors.Add("Missing script: " + go.name);
            foreach (var component in go.GetComponents<Component>().Where(c => c != null))
            {
                var p = new SerializedObject(component).GetIterator();
                while (p.Next(true))
                    if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && p.objectReferenceEntityIdValue != default)
                        errors.Add("Missing reference: " + go.name + "." + p.propertyPath);
            }
        }
        var actor = objects.SelectMany(g => g.GetComponents<CharacterAbilityController>()).Single();
        var progress = actor.GetComponent<LevelProgressController>();
        foreach (string field in new[] { "start", "objective", "completionBanner", "levelCamera" })
            if (new SerializedObject(progress).FindProperty(field).objectReferenceValue == null) errors.Add("Missing progress binding: " + field);
        var states = objects.SelectMany(g => g.GetComponents<WorldStageObject>()).ToArray();
        foreach (var state in states)
            if (new SerializedObject(state).FindProperty("character").objectReferenceValue != actor) errors.Add("Unbound world state: " + state.name);
        int hazards = objects.Sum(g => g.GetComponents<Day2ElectricHazard>().Length);
        int carts = objects.Sum(g => g.GetComponents<ShuttlePlatform2D>().Length);
        int beers = objects.Sum(g => g.GetComponents<Day3Bottle>().Length);
        int callbacks = new SerializedObject(progress).FindProperty("onRespawn.m_PersistentCalls.m_Calls").arraySize;
        var camera = Camera.main.GetComponent<RoomCameraController>();
        Require(hazards == 11 && carts == 4 && states.Length == 8 && beers == 4, "Unexpected object counts.");
        Require(callbacks == hazards + carts + beers, "Reset event is missing obstacle targets.");
        Require(camera.RoomCount == 8 && camera.Target == actor.transform, "Camera rooms or target are wrong.");
        Require(EditorBuildSettings.scenes.Any(s => s.path == "Assets/Scenes/Day2.unity" && s.enabled), "Day2 is not enabled in Build Profiles.");
        if (errors.Count > 0) throw new Exception(string.Join("\n", errors));
        string result = $"PASS: Day2 has {objects.Length} Prefab GameObjects, 8 camera rooms, {hazards} electric hazards, {carts} carts, {beers} beer pickups, {states.Length} world observers and {callbacks} reset connections; no missing scripts/references; scene enabled in Build Profiles.";
        File.WriteAllText(Output + "scene-audit.txt", result);
        return result;
    }

    private static void Capture(Camera camera, string file, int width = 1280, int height = 720)
    {
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = new RenderTexture(width, height, 24);
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Output + file + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            target.Release();
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(target);
        }
    }

    public static string CaptureEditor()
    {
        Require(!EditorApplication.isPlaying, "Use the saved scene outside Play mode.");
        var camera = Camera.main;
        Vector3 position = camera.transform.position;
        float size = camera.orthographicSize, aspect = camera.aspect;
        try
        {
            camera.orthographicSize = 5.625f;
            for (int i = 0; i < 8; i++)
            {
                camera.aspect = 16f / 9f;
                camera.transform.position = new Vector3(10f + 20f * i, 5.625f, -10f);
                Capture(camera, "room-" + (i + 1));
            }
            camera.aspect = 160f / 11.25f;
            camera.transform.position = new Vector3(80f, 5.625f, -10f);
            Capture(camera, "overview", 2560, 180);
        }
        finally { camera.transform.position = position; camera.orthographicSize = size; camera.aspect = aspect; }
        return "Rendered all eight Day2 rooms and the complete street overview.";
    }
}
