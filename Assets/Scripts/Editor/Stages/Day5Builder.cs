using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace OverMyDeadBody.Editor
{
    // Day 5 layout scene: the web Day 4 rooms 4-1～4-20 as walkable terrain only. New mechanisms are static placeholders.
    public static class Day5Builder
    {
        public const string DataPath = "verification/day4-prototype/web/rooms-v3.json";
        public const string ScenePath = "Assets/Scenes/Day5.unity";
        private const float T = Day3Room.TileSize;
        private static Sprite white;
        private static Material material;

        [MenuItem("Over My Dead Body/Day 5/Build Metro Layout (4-1～4-20)")]
        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before building Day5.");
            white = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Day3/Placeholder/white.png");
            material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/Day3/Day3Sprites.mat");
            var runnerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab");
            if (white == null || material == null || runnerPrefab == null) throw new InvalidDataException("Day3 placeholder sprite, material or Runner.prefab is missing.");
            var ids = Enumerable.Range(1, 20).Select(i => $"L4-{i}").ToArray();
            var all = JArray.Parse(File.ReadAllText(DataPath)).Children<JObject>().ToDictionary(o => (string)o["id"]);
            var defs = ids.Select(id => all.TryGetValue(id, out var o) ? o : throw new InvalidDataException(DataPath + " has no " + id)).ToArray();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mapRoot = new GameObject("Day5 · 捷運站 4-1～4-20");
            var level = mapRoot.AddComponent<LevelWorldState>();
            var entries = new List<Day3Route.Room>();
            for (int i = 0; i < defs.Length; i++)
            {
                var room = BuildRoom(defs[i], i, i + 1 < ids.Length ? ids[i + 1] : "", i > 0 ? ids[i - 1] : null);
                room.transform.SetParent(mapRoot.transform, false);
                room.transform.position = new Vector3(i * Day3Room.Size.x, 0f, 0f);
                entries.Add(new Day3Route.Room { data = room.GetComponent<Day3Room>(), spawn = room.transform.Find("Spawn") });
            }

            var runner = (GameObject)PrefabUtility.InstantiatePrefab(runnerPrefab);
            runner.name = "Runner";
            runner.transform.position = entries[0].spawn.position;
            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 5.625f; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.07f, 0.08f, 0.12f);
            Vector3 first = entries[0].data.transform.position + (Vector3)(Day3Room.Size * 0.5f);
            camera.transform.position = new Vector3(first.x, first.y, -10f);
            var roomCamera = cameraObject.AddComponent<RoomCameraController>();
            roomCamera.Configure(runner.transform, entries.Select(r => new RoomCameraController.RoomFrame(r.data.id, r.data.transform, new Rect(Vector2.zero, Day3Room.Size), r.data.at)).ToArray());

            var progress = runner.AddComponent<LevelProgressController>();
            Set(progress, "start", entries[0].spawn); Set(progress, "fallLimit", -2f); Set(progress, "completionBanner", Banner()); Set(progress, "levelCamera", roomCamera);
            var route = runner.AddComponent<Day3Route>();
            Set(route, "roomCamera", roomCamera);
            var so = new SerializedObject(route); var list = so.FindProperty("rooms"); list.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("data").objectReferenceValue = entries[i].data;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("spawn").objectReferenceValue = entries[i].spawn;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener((UnityEvent)typeof(LevelProgressController).GetField("onRespawn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(progress), route.ResetCurrentRoom);
            Set(level, "character", runner.GetComponent<CharacterAbilityController>());
            LevelMusicInstaller.EnsureScene(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save " + ScenePath);
            string report = $"Day5 built: {entries.Count} rooms (4-1～4-20) from {DataPath} → {ScenePath}";
            Debug.Log(report);
            return report;
        }

        private static GameObject BuildRoom(JObject def, int index, string next, string prev)
        {
            string id = (string)def["id"];
            string[] rows = def["tiles"].Values<string>().ToArray(), drunk = def["drunk"]?.Values<string>().ToArray();
            if (rows.Length != 18 || rows.Any(r => r.Length != 32)) throw new InvalidDataException(id + " must be 32 × 18.");
            var root = new GameObject("Room " + id);
            var data = root.AddComponent<Day3Room>();
            data.id = id; data.roomName = (string)def["name"]; data.theme = "metro"; data.at = new Vector2Int(index, 0);
            data.staticLayers = Child(root.transform, "Static");
            Rect(root.transform, "Backdrop", Day3Room.Size * 0.5f, Day3Room.Size, new Color(0.11f, 0.13f, 0.19f), -100);
            if (def["line"] != null) Rect(root.transform, "Metro Track (placeholder)", new Vector2(10f, 3.5f * T), new Vector2(20f, 3f * T), new Color(0.28f, 0.82f, 0.75f, 0.08f), -90);
            Fill(data.staticLayers.transform, rows, false);
            if (drunk != null) { var d = Child(root.transform, "Drunk Overlay (reference)"); Fill(d.transform, drunk, true); d.SetActive(false); }
            for (int x = 0; x <= 32; x++) Rect(root.transform, "Grid", new Vector2(x * T, 5.625f), new Vector2(0.012f, 11.25f), new Color(1f, 1f, 1f, 0.04f), 1);
            for (int y = 0; y <= 18; y++) Rect(root.transform, "Grid", new Vector2(10f, y * T), new Vector2(20f, 0.012f), new Color(1f, 1f, 1f, 0.04f), 1);
            for (int r = 0; r < 18; r++) for (int x = 0; x < 32; x++) if (rows[r][x] == 'P')
            { var s = Child(root.transform, "Spawn"); s.transform.localPosition = new Vector2((x + 0.5f) * T, (17 - r) * T + 0.77f); }
            if (root.transform.Find("Spawn") == null) throw new InvalidDataException(id + " needs one P spawn.");
            Exit(root.transform, data, id, "right", next);
            if (prev != null) Exit(root.transform, data, id, "left", prev);
            return root;
        }

        // Solid cells merge into one collider per run. Colours follow the web build; anything that moves or reacts stays still here.
        private static void Fill(Transform parent, string[] rows, bool drunkLayer)
        {
            for (int r = 0; r < 18; r++)
            for (int x = 0; x < 32;)
            {
                char c = rows[r][x]; int w = 1;
                while (x + w < 32 && rows[r][x + w] == c) w++;
                Place(parent, c, x, r, w, drunkLayer);
                x += w;
            }
        }

        private static void Place(Transform parent, char c, int x, int r, int w, bool drunkLayer)
        {
            if (c == '.' || c == 'P' || c == '_') return;
            Vector2 bottom = new((x + w * 0.5f) * T, (17 - r) * T), center = bottom + Vector2.up * T * 0.5f, size = new(w * T, T);
            string name = $"{c} ({x},{r})";
            // web SOLID = "#X><SGgCZB~": sensor doors (G/g) start open and shutters (Z) are left open; trash (B) is a placeholder.
            if ("#X<>SC~M".Contains(c))
            {
                var go = Child(parent, Label(c) + " " + name); go.transform.localPosition = center;
                go.AddComponent<BoxCollider2D>().size = size;
                Rect(go.transform, "Surface", Vector2.zero, size - Vector2.one * 0.014f, Colour(c, drunkLayer), 0);
                if (c != '#') Rect(go.transform, "Top", new Vector2(0f, T * 0.44f), new Vector2(size.x, 0.06f), Color.Lerp(Colour(c, drunkLayer), Color.white, 0.35f), 1);
                return;
            }
            if (c == '=')
            {
                var go = Child(parent, Label(c) + " " + name); go.transform.localPosition = bottom + Vector2.up * T * 0.9f;
                var box = go.AddComponent<BoxCollider2D>(); box.size = new Vector2(w * T, T * 0.12f); box.usedByEffector = true;
                go.AddComponent<PlatformEffector2D>().useOneWay = true;
                Rect(go.transform, "Surface", Vector2.zero, box.size, Colour(c, drunkLayer), 0);
                return;
            }
            var marker = Child(parent, Label(c) + " " + name + " (placeholder)");
            bool strip = c == '^' || c == 'E';
            marker.transform.localPosition = strip ? bottom + Vector2.up * 0.1f : center;
            Rect(marker.transform, "Visual", Vector2.zero, strip ? new Vector2(w * T, 0.2f) : size - Vector2.one * 0.1f, Colour(c, drunkLayer), strip ? 3 : 2);
        }

        private static string Label(char c) => c switch
        {
            '#' => "Wall", 'X' => "Crate", '<' => "Belt Left", '>' => "Belt Right", 'S' => "Sofa", 'C' => "Cardboard Box", '~' => "Wine Puddle", 'M' => "Cart",
            '=' => "Ledge", '^' => "Glass", 'E' => "Third Rail", 'D' => "Bottle", '*' => "Cocktail", 'B' => "Trash Monster", 'G' => "Sensor Door", 'g' => "Sensor Bridge",
            'H' => "Sensor Field", 'Z' => "Shutter", 'r' => "Chair Guard", 'R' => "Guard", _ => "Tile"
        };

        private static Color Colour(char c, bool drunkLayer) => c switch
        {
            '#' => drunkLayer ? new Color(0.95f, 0.7f, 0.35f) : new Color(0.44f, 0.47f, 0.52f),
            'X' => new Color(0.54f, 0.35f, 0.17f), 'C' => new Color(0.72f, 0.56f, 0.36f), 'S' => new Color(0.48f, 0.23f, 0.37f), '~' => new Color(0.76f, 0.25f, 0.42f),
            '<' or '>' => new Color(0.37f, 0.48f, 0.61f), 'M' => new Color(0.55f, 0.6f, 0.68f), '=' => new Color(0.75f, 0.8f, 0.88f),
            '^' => new Color(0.79f, 0.93f, 0.96f, 0.9f), 'E' => new Color(1f, 0.42f, 0.42f, 0.9f), 'D' => new Color(0.94f, 0.64f, 0.23f, 0.85f), '*' => new Color(1f, 0.85f, 0.3f, 0.85f),
            'B' => new Color(0.3f, 0.55f, 0.3f, 0.8f), 'G' or 'g' or 'H' => new Color(0.28f, 0.82f, 0.75f, 0.3f), 'Z' => new Color(0.29f, 0.32f, 0.38f, 0.5f),
            'r' or 'R' => new Color(0.85f, 0.3f, 0.3f, 0.6f), _ => new Color(1f, 0f, 1f, 0.6f)
        };

        private static void Exit(Transform root, Day3Room data, string id, string side, string target)
        {
            data.exits.Add(new Day3Room.Exit { side = side, target = target });
            var go = Child(root, side + " Exit"); go.transform.localPosition = new Vector2(side == "right" ? 19.97f : 0.03f, 5.625f);
            var box = go.AddComponent<BoxCollider2D>(); box.size = new Vector2(0.14f, 11.25f); box.isTrigger = true;
            var portal = go.AddComponent<Day3RoomExit>(); Set(portal, "fromRoom", id); Set(portal, "targetRoom", target); Set(portal, "side", side);
        }

        private static GameObject Banner()
        {
            var canvasObject = new GameObject("Day5 Complete", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var text = Child(canvasObject.transform, "Text").AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize = 48; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white;
            text.text = "4-1～4-20 地形走完";
            var rt = text.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            canvasObject.SetActive(false);
            return canvasObject;
        }

        private static GameObject Child(Transform parent, string name) { var go = new GameObject(name); go.transform.SetParent(parent, false); return go; }
        private static SpriteRenderer Rect(Transform parent, string name, Vector2 position, Vector2 size, Color color, int order)
        {
            var go = Child(parent, name); go.transform.localPosition = position;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = white; sr.sharedMaterial = material; sr.drawMode = SpriteDrawMode.Sliced; sr.size = size; sr.color = color; sr.sortingOrder = order;
            return sr;
        }
        private static void Set(UnityEngine.Object target, string field, object value)
        {
            var so = new SerializedObject(target); SerializedProperty p = so.FindProperty(field);
            if (p == null) throw new MissingFieldException(target.GetType().Name, field);
            if (value is UnityEngine.Object obj) p.objectReferenceValue = obj;
            else if (value is float f) p.floatValue = f;
            else if (value is string s) p.stringValue = s;
            else throw new InvalidOperationException("Unsupported serialized value " + field);
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(target);
        }
    }
}
