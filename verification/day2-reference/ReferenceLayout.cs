using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ReferenceLayout
{
    const string ScenePath = "Assets/Scenes/Day2.unity";
    const string Output = "verification/day2-reference/";
    const string BeerPrefab = "Assets/Prefabs/Day2/Props/Beer Pickup.prefab";
    static JObject Data => JObject.Parse(File.ReadAllText("Assets/Settings/Day2/Layout.json"));
    static GameObject[] Objects(Scene scene) => scene.GetRootGameObjects()
        .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
    static void Require(bool value, string reason) { if (!value) throw new Exception(reason); }
    static void Record(Transform t)
    {
        EditorUtility.SetDirty(t);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
    }

    static Transform Group(GameObject root, string name)
    {
        var parent = root.transform.Find(name);
        if (parent != null) return parent;
        var group = new GameObject(name);
        SceneManager.MoveGameObjectToScene(group, root.scene);
        group.transform.SetParent(root.transform, false);
        return group.transform;
    }

    static void Place(GameObject go, JObject data, GameObject[] rooms, string group)
    {
        int room = Mathf.FloorToInt((float)data["x"] / 1280f);
        var parent = Group(rooms[room], group);
        if (go.scene != parent.gameObject.scene)
        {
            go.transform.SetParent(null, false);
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
        }
        go.transform.SetParent(parent, false);
        go.name = (string)data["name"];
        go.transform.localPosition = new Vector3(((float)data["x"] - room * 1280f) / 64f, (float)data["y"] / 64f, 0f);
        if (data["scale"] != null) go.transform.localScale = new Vector3((float)data["scale"], (float)data["scale"], 1f);
        Record(go.transform);
    }

    public static string Apply()
    {
        Require(!EditorApplication.isPlaying, "Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        Require(scene.path == ScenePath && !scene.isDirty, "D2 must be open and saved.");
        var data = Data;
        var rooms = new GameObject[8];
        try
        {
            for (int i = 0; i < 8; i++) rooms[i] = PrefabUtility.LoadPrefabContents($"Assets/Prefabs/Day2/Rooms/Street {i + 1:00}.prefab");
            var beers = rooms.SelectMany(g => g.GetComponentsInChildren<Day3Bottle>(true)).ToArray();
            Require(beers.Length == 4 || beers.Length == 10, "Unexpected existing beer count.");
            if (beers.Length == 4)
            {
                string[] oldNames = { "Beer 1", "Beer 3", "Beer 5", "Beer 7" };
                int[] targets = { 0, 5, 7, 8 };
                for (int i = 0; i < oldNames.Length; i++)
                    Place(beers.Single(b => b.name == oldNames[i]).gameObject, (JObject)data["beers"][targets[i]], rooms, "Platforms and Props");
            }
            foreach (JObject placement in data["beers"])
            {
                var go = rooms.SelectMany(g => g.GetComponentsInChildren<Day3Bottle>(true))
                    .SingleOrDefault(b => b.name == (string)placement["name"])?.gameObject;
                if (go == null)
                {
                    int room = Mathf.FloorToInt((float)placement["x"] / 1280f);
                    go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BeerPrefab), rooms[room].scene);
                }
                Place(go, placement, rooms, "Platforms and Props");
            }
            foreach (JObject placement in data["npcs"])
            {
                var go = rooms.SelectMany(g => g.GetComponentsInChildren<Animator>(true))
                    .Single(a => a.name == (string)placement["name"]).gameObject;
                Place(go, placement, rooms, "Street NPCs");
            }
            for (int i = 0; i < 8; i++) PrefabUtility.SaveAsPrefabAsset(rooms[i], $"Assets/Prefabs/Day2/Rooms/Street {i + 1:00}.prefab");
        }
        finally
        {
            foreach (var room in rooms) if (room != null) PrefabUtility.UnloadPrefabContents(room);
        }
        var live = Objects(scene);
        foreach (JObject placement in data["beers"])
        {
            var beer = live.Select(g => g.GetComponent<Day3Bottle>()).Where(b => b != null)
                .Single(b => b.name == (string)placement["name"]);
            // Replace the earlier manually moved Beer 1 transform override, too.
            Undo.RecordObject(beer.transform, "Align D2 to reference");
            beer.transform.position = new Vector3((float)placement["x"] / 64f, (float)placement["y"] / 64f, 0f);
            beer.transform.localScale = new Vector3((float)placement["scale"], (float)placement["scale"], 1f);
            Record(beer.transform);
        }
        var progress = live.Select(g => g.GetComponent<LevelProgressController>()).Single(p => p != null);
        var settings = new SerializedObject(progress);
        settings.FindProperty("openingObjective").stringValue = "跳上平台收集啤酒，觀察電線通電週期。";
        settings.ApplyModifiedPropertiesWithoutUndo();
        var onRespawn = (UnityEvent)typeof(LevelProgressController).GetField("onRespawn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(progress);
        for (int i = onRespawn.GetPersistentEventCount() - 1; i >= 0; i--)
            if (onRespawn.GetPersistentTarget(i) == null || onRespawn.GetPersistentTarget(i) is Day3Bottle)
                UnityEventTools.RemovePersistentListener(onRespawn, i);
        foreach (var beer in live.Select(g => g.GetComponent<Day3Bottle>()).Where(b => b != null).OrderBy(b => b.name))
            UnityEventTools.AddPersistentListener(onRespawn, beer.ResetBottle);
        EditorUtility.SetDirty(progress);
        PrefabUtility.RecordPrefabInstancePropertyModifications(progress);
        var checkpoint = live.Single(g => g.name == "Checkpoint 5").GetComponent<LevelTrigger>();
        var cp = new SerializedObject(checkpoint);
        cp.FindProperty("nextObjective").stringValue = "商店前留意醉漢，跳過他並觀察醉態降低的地面。";
        cp.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(checkpoint);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return Audit();
    }

    public static string Audit()
    {
        var scene = SceneManager.GetActiveScene();
        Require(scene.path == ScenePath, "Open D2.");
        var all = Objects(scene);
        var beers = all.Select(g => g.GetComponent<Day3Bottle>()).Where(b => b != null).ToArray();
        Require(beers.Length == 10, "Expected 10 reference pickups.");
        var lines = new List<string>();
        foreach (var section in new[] { "beers", "npcs" })
        foreach (JObject placement in Data[section])
        {
            var go = section == "beers" ? beers.Single(b => b.name == (string)placement["name"]).gameObject
                : all.Single(g => g.name == (string)placement["name"] && g.GetComponent<Animator>() != null);
            var expected = new Vector3((float)placement["x"] / 64f, (float)placement["y"] / 64f, 0f);
            Require(PrefabUtility.IsPartOfPrefabInstance(go), "Placement lost prefab link: " + go.name);
            Require(Vector3.Distance(go.transform.position, expected) < 0.001f, "Placement differs: " + go.name);
            int room = Mathf.FloorToInt((float)placement["x"] / 1280f) + 1;
            Require(go.transform.IsChildOf(all.Single(g => g.name == $"Street {room:00}").transform), "Wrong room: " + go.name);
            lines.Add($"{go.name}: ({expected.x:F5}, {expected.y:F5}), Street {room:00}");
        }
        foreach (var go in all)
        {
            Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) == 0, "Missing script: " + go.name);
            foreach (var component in go.GetComponents<Component>().Where(c => c != null))
            {
                var p = new SerializedObject(component).GetIterator();
                while (p.Next(true))
                    if (p.propertyType == SerializedPropertyType.ObjectReference)
                        Require(p.objectReferenceValue != null || p.objectReferenceEntityIdValue == default,
                            "Missing reference: " + go.name + "." + p.propertyPath);
            }
        }
        var progress = all.Select(g => g.GetComponent<LevelProgressController>()).Single(p => p != null);
        var reset = new SerializedObject(progress).FindProperty("onRespawn.m_PersistentCalls.m_Calls");
        Require(reset.arraySize == 25, "Expected 25 electric/cart/pickup reset callbacks.");
        var callbackTargets = Enumerable.Range(0, reset.arraySize).Select(i => reset.GetArrayElementAtIndex(i)
            .FindPropertyRelative("m_Target").objectReferenceValue).ToArray();
        Require(beers.All(b => callbackTargets.Count(t => t == b) == 1), "Pickup reset is missing or duplicated.");
        Require(all.Count(g => g.GetComponent<Day2ElectricHazard>() != null) == 11, "Electric hazards changed.");
        Require(all.Count(g => g.GetComponent<ShuttlePlatform2D>() != null) == 4, "Cart routes changed.");
        Require(Camera.main.GetComponent<RoomCameraController>().RoomCount == 8, "Camera room count changed.");
        string result = "PASS: all 12 reference placements, correct parent rooms, 10 pickups, 25 reset callbacks, prefab links, scripts/references, 11 electric hazards, 4 carts and 8 camera rooms.\n" + string.Join("\n", lines);
        File.WriteAllText(Output + "scene-audit.txt", result);
        return result;
    }

    public static string Capture(string prefix)
    {
        var camera = Camera.main;
        var position = camera.transform.position;
        var size = camera.orthographicSize;
        var aspect = camera.aspect;
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = new RenderTexture(10240, 720, 24);
        var image = new Texture2D(10240, 720, TextureFormat.RGB24, false);
        try
        {
            camera.transform.position = new Vector3(80f, 5.625f, -10f);
            camera.orthographicSize = 5.625f;
            camera.aspect = 10240f / 720f;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 10240, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes(Output + prefix + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.transform.position = position;
            camera.orthographicSize = size;
            camera.aspect = aspect;
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            target.Release();
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
        }
        return "Rendered " + Output + prefix + ".png";
    }
}
