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
using UnityEngine.UI;
using B = OverMyDeadBody.Editor.Day3ReferenceBuilder;

namespace OverMyDeadBody.Editor
{
    // Day 5: the web Day 4 metro rooms 4-1～4-20 (easy terrain), built with the Day3 room builder so the old mechanisms work,
    // plus the tier-2 body throw, board walls, the third rail, trains (Day5Train) and bin monsters (Day5Bin).
    // The story rooms L4-S1～S5 sit between them in the web order (Day5StoryRooms); the boss rooms and L4-S6 are not built yet.
    // Where the web build and Unity disagree, Unity wins (Day3 bottle loop: 0.8 s world delay, a recalled body keeps its bottle spent).
    public static class Day5Builder
    {
        public const string DataPath = "verification/day4-prototype/web/rooms-easy.json"; // 簡單版地形
        public const string ScenePath = "Assets/Scenes/Day5.unity";
        public const string ThrowBodyPath = "Assets/Prefabs/Day5/Throw Body.prefab";

        [MenuItem("Over My Dead Body/Day 5/Build Metro Layout (4-1～4-20 + story)")]
        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before building Day5.");
            B.PrepareShared();
            var runnerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab");
            var loadout = AssetDatabase.LoadAssetAtPath<CharacterLoadout>("Assets/Settings/Day3/Day3Loadout.asset");
            if (runnerPrefab == null || loadout == null) throw new InvalidDataException("Runner.prefab or the Day3 loadout is missing.");
            BuildThrowBody(); BuildPlank(); BuildLoadout(loadout);
            var order = JArray.Parse(File.ReadAllText(DataPath)).Children<JObject>().ToList();
            var all = order.ToDictionary(o => (string)o["id"]);
            var ids = Day5StoryRooms.RoomIds(order);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mapRoot = new GameObject("Day5 · 捷運站 4-1～4-20");
            var level = mapRoot.AddComponent<LevelWorldState>();
            var entries = new List<Day3Route.Room>();
            for (int i = 0; i < ids.Length; i++)
            {
                if (!all.TryGetValue(ids[i], out var web)) throw new InvalidDataException(DataPath + " has no " + ids[i]);
                var room = BuildRoom(web, i, ids, order);
                room.transform.SetParent(mapRoot.transform, false);
                room.transform.position = new Vector3(i * Day3Room.Size.x, 0f, 0f);
                entries.Add(new Day3Route.Room { data = room.GetComponent<Day3Room>(), spawn = room.transform.Find("Spawn") });
            }

            var runner = (GameObject)PrefabUtility.InstantiatePrefab(runnerPrefab);
            runner.name = "Runner";
            runner.transform.position = entries[0].spawn.position;
            var actor = runner.GetComponent<CharacterAbilityController>();
            // Load after NewScene: a Single-mode new scene unloads assets loaded before it.
            B.Set(actor, "initialLoadout", AssetDatabase.LoadAssetAtPath<CharacterLoadout>(LoadoutPath));
            var bodies = runner.AddComponent<Day3BodyController>();
            B.Set(bodies, "bodyPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(PlankPath));
            B.Set(bodies, "throwBodyPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(ThrowBodyPath));
            runner.AddComponent<Day5Launcher>();
            runner.AddComponent<Day5Pilot>();
            runner.AddComponent<Day5RoomCulling>();

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 5.625f; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.07f, 0.08f, 0.12f);
            Vector3 first = entries[0].data.transform.position + (Vector3)(Day3Room.Size * 0.5f);
            camera.transform.position = new Vector3(first.x, first.y, -10f);
            var roomCamera = cameraObject.AddComponent<RoomCameraController>();
            roomCamera.Configure(runner.transform, entries.Select(r => new RoomCameraController.RoomFrame(r.data.id, r.data.transform, new Rect(Vector2.zero, Day3Room.Size), r.data.at)).ToArray());

            SharedWorldInstaller.AddStatusHud(scene);
            var progress = runner.TryGetComponent<LevelProgressController>(out var p0) ? p0 : runner.AddComponent<LevelProgressController>();
            B.Set(progress, "start", entries[0].spawn); B.Set(progress, "fallLimit", -2f); B.Set(progress, "completionBanner", Banner()); B.Set(progress, "levelCamera", roomCamera);
            var route = runner.TryGetComponent<Day3Route>(out var r0) ? r0 : runner.AddComponent<Day3Route>();
            B.Set(route, "roomCamera", roomCamera);
            var so = new SerializedObject(route); var list = so.FindProperty("rooms"); list.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("data").objectReferenceValue = entries[i].data;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("spawn").objectReferenceValue = entries[i].spawn;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener(B.Event(progress, "onRespawn"), route.ResetCurrentRoom);
            B.Set(level, "character", actor);
            B.BuildAudio(runner.GetComponent<PlatformerMotor>());
            LevelMusicInstaller.EnsureScene(scene);
            SimpleGameMenuInstaller.EnsureScene(scene, "Day5");
            GameFlowInstaller.ConfigureLink(scene, GameStage.Day5, GameStage.Intro);
            // The Unity runner stands 4 px above the floor (motor skin) and a launch lifts him 2 px more than the web's: the
            // bottle's pickup box reaches 8 px higher so the web's flights over a bottle still pick it up.
            foreach (var bottle in mapRoot.GetComponentsInChildren<Day3AnchorBottle>(true))
                if (bottle.TryGetComponent(out BoxCollider2D box)) { box.size += new Vector2(0f, 0.125f); box.offset += new Vector2(0f, 0.0625f); }
            Day5StoryRooms.Dress(scene, entries.Select(e => e.data).ToArray(), all);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save " + ScenePath);
            string report = $"Day5 built: {entries.Count} rooms (4-1～4-20 + story) from {DataPath} → {ScenePath}, " +
                $"{mapRoot.GetComponentsInChildren<Day3AnchorBottle>(true).Length} bottles, {mapRoot.GetComponentsInChildren<Day5Breakable>(true).Length} breakables";
            Debug.Log(report);
            return report;
        }

        // One web room in the Unity layout: its index in ids, the exit to the next one, carts, trains and art.
        internal static GameObject BuildRoom(JObject web, int index, string[] ids, List<JObject> order)
        {
            var room = B.BuildRoom(GameStage.Day3, Convert(web, index, index + 1 < ids.Length ? ids[index + 1] : null, index > 0 ? ids[index - 1] : null));
            MergeCarts(room, web);
            BuildTrains(room, web, order.TakeWhile(o => o != web).Count(o => o["boss"] == null));
            Day5RoomArt.Apply(room.GetComponent<Day3Room>());
            return room;
        }

        // Web trains: room.trains, then the room's stretch of the METRO line (rail row 17, 1100 px, 900 px/s, every 3.5 s (Chris 2026-12-04; web 4.5),
        // rightwards). The line keeps a day clock shifted by how far down the line the room is, so one train runs through.
        private static void BuildTrains(GameObject room, JObject web, int lineIndex)
        {
            var list = (web["trains"] as JArray ?? new JArray()).Children<JObject>().Select(o => (JObject)o.DeepClone()).ToList();
            JToken line = web["line"];
            if (line != null && !(line.Type == JTokenType.Boolean && !(bool)line))
            {
                var metro = new JObject { ["rail"] = 17, ["len"] = 1100, ["speed"] = 900, ["period"] = 3.5, ["dir"] = 1 };
                if (line is JObject custom) foreach (var p in custom.Properties()) metro[p.Name] = p.Value;
                metro["global"] = true; metro["roof"] = !(line is JObject l && l["roof"]?.Type == JTokenType.Boolean && !(bool)l["roof"]);
                metro["offset"] = lineIndex * 1280f / (float)metro["speed"];
                list.Add(metro);
            }
            if (list.Count == 0) return;
            var data = room.GetComponent<Day3Room>();
            var holder = B.Child(room.transform, "Trains");
            // The trains' pictures show only inside their own room (the neighbours sit right next to it).
            var maskRenderer = B.Rectangle(holder.transform, "Room Mask", Day3Room.Size * 0.5f, Vector2.one, Color.white, 0);
            Sprite white = maskRenderer.sprite; GameObject maskObject = maskRenderer.gameObject; UnityEngine.Object.DestroyImmediate(maskRenderer);
            var mask = maskObject.AddComponent<SpriteMask>(); mask.sprite = white; mask.enabled = false;
            maskObject.transform.localScale = new Vector3(Day3Room.Size.x / white.bounds.size.x, Day3Room.Size.y / white.bounds.size.y, 1f);
            mask.isCustomRangeActive = true; mask.backSortingOrder = 25; mask.frontSortingOrder = 35;
            for (int k = 0; k < list.Count; k++)
            {
                var o = list[k];
                float rail = (float?)o["rail"] ?? 17f; bool roof = (bool?)o["roof"] ?? true;
                var go = B.Child(holder.transform, $"Train {k}");
                go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                var top = go.AddComponent<BoxCollider2D>(); top.size = new Vector2(1f, 0.12f);
                if (roof) { top.usedByEffector = true; var effector = go.AddComponent<PlatformEffector2D>(); effector.useOneWay = true; effector.surfaceArc = 120f; }
                var body = B.Rectangle(go.transform, "Train Body", Vector2.zero, Vector2.one, new Color(0.85f, 0.87f, 0.9f), 30);
                var stripe = B.Rectangle(go.transform, "Train Stripe", Vector2.zero, Vector2.one, new Color(0f, 0.44f, 0.74f), 31);
                var band = B.Rectangle(holder.transform, $"Train {k} Warning", new Vector2(10f, (720f - rail * 40f + 60f) / 64f), new Vector2(20f, 120f / 64f), new Color(1f, 0.3f, 0.23f, 0.18f), 29);
                var lamp = B.Rectangle(holder.transform, $"Train {k} Lamp", Vector2.zero, Vector2.one * 0.375f, new Color(1f, 0.3f, 0.23f), 40);
                foreach (var r in new[] { body, stripe, band, lamp }) r.enabled = false;
                var train = go.AddComponent<Day5Train>();
                B.Set(train, "room", data); B.Set(train, "rail", rail); B.Set(train, "length", (float?)o["len"] ?? 1100f);
                B.Set(train, "speed", (float?)o["speed"] ?? 900f); B.Set(train, "period", (float?)o["period"] ?? 4.5f); B.Set(train, "offset", (float?)o["offset"] ?? 0f);
                B.Set(train, "direction", (int?)o["dir"] ?? 1); B.Set(train, "drunkDirection", (int?)o["drunkDir"] ?? 0);
                B.Set(train, "roof", roof); B.Set(train, "global", (bool?)o["global"] ?? false);
                B.Set(train, "body", body); B.Set(train, "stripe", stripe); B.Set(train, "lamp", lamp); B.Set(train, "band", band); B.Set(train, "order", k); B.Set(train, "mask", mask);
            }
        }

        // Web: a run of M is one cart that wide (4-4: four tiles, 185 px/s, heading left). The Day3 builder made a 2-tile cart per M.
        private static void MergeCarts(GameObject room, JObject web)
        {
            const float T = Day3Room.TileSize;
            const string Solid = "#BC<>SGgV~ZX";
            string[] rows = web["tiles"].Values<string>().ToArray();
            for (int r = 0; r < 18; r++)
            for (int x = 0; x < 32; x++)
            {
                if (rows[r][x] != 'M' || (x > 0 && rows[r][x - 1] == 'M')) continue;
                int n = 0; while (x + n < 32 && rows[r][x + n] == 'M') n++;
                var carts = Enumerable.Range(x, n).Select(c => room.GetComponentsInChildren<ShuttlePlatform2D>(true).FirstOrDefault(s => s.name == $"Cart ({c},{r})")).Where(s => s != null).ToArray();
                if (carts.Length == 0) continue;
                var cart = carts[0];
                for (int k = 1; k < carts.Length; k++) UnityEngine.Object.DestroyImmediate(carts[k].gameObject);
                float center = (x + n * 0.5f) * T;
                cart.transform.localPosition = new Vector3(center, cart.transform.localPosition.y, 0f);
                var box = cart.GetComponent<BoxCollider2D>(); box.size = new Vector2(n * T, box.size.y);
                var visual = cart.transform.Find("Visual"); if (visual != null) visual.localScale = new Vector3(visual.localScale.x * n * 0.5f, visual.localScale.y, 1f);
                bool Free(int c) => c >= 0 && c < 32 && Solid.IndexOf(rows[r][c]) < 0;
                int left = x, right = x + n - 1;
                while (Free(left - 1)) left--; while (Free(right + 1)) right++;
                B.Set(cart, "speed", ((float?)web["cart"] ?? 120f) / 64f);
                B.Set(cart, "startRight", ((int?)web["cartDir"] ?? 1) > 0);
                B.Set(cart, "leftTravel", (x - left) * T);
                B.Set(cart, "rightTravel", (right - (x + n - 1)) * T);
                cart.name = $"Cart ({x},{r}) ×{n}";
            }
        }

        // Web Day 4 room → the Day3 reference format (tiles, stages["1"] overlay, exits, shutter and cart settings).
        private static JObject Convert(JObject web, int index, string next, string prev)
        {
            string[] rows = web["tiles"].Values<string>().ToArray();
            var exits = new JObject { ["right"] = next }; // web Day 4 has no way back: the left edge is a wall
            var def = new JObject
            {
                ["id"] = web["id"], ["name"] = web["name"], ["theme"] = "metro", ["at"] = new JArray(index, 0),
                ["tiles"] = new JArray(rows), ["exits"] = exits,
            };
            if (web["drunk"] is JArray drunk) def["stages"] = new JObject { ["1"] = drunk };
            if (web["cart"] != null) def["cartSpeed"] = web["cart"];
            if (web["trashDir"] != null) def["trashDir"] = web["trashDir"]; // the way the bins first walk (web: left unless set)
            // Web: shut for `closed` s in all; Unity's drop and lift come out of that, so the beat stays the same.
            if (web["shutter"] is JObject s)
            {
                var offsets = new JObject();
                foreach (JProperty p in (s["offs"] as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
                {
                    int x = int.Parse(p.Name);
                    for (int r = 0; r < 18; r++) if (rows[r][x] == 'Z') offsets[$"{x},{r}"] = p.Value;
                }
                def["shutter"] = new JObject { ["open"] = s["open"] ?? 1.4f, ["shut"] = Mathf.Max(0.05f, ((float?)s["closed"] ?? 0.9f) - Day3Shutter.Drop - Day3Shutter.Lift), ["offsets"] = offsets };
            }
            return def;
        }

        // Day3's J/K skills with Day 4's 3 s world delay (企劃書【已定】; 小仔 2026-12-01: Day5 uses 3 s, the other days keep 0.8 s).
        public const string LoadoutPath = "Assets/Settings/Day5/Day5Loadout.asset";
        private static void BuildLoadout(CharacterLoadout day3)
        {
            Directory.CreateDirectory("Assets/Settings/Day5");
            T Asset<T>(string path) where T : ScriptableObject
            {
                var a = AssetDatabase.LoadAssetAtPath<T>(path);
                if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
                return a;
            }
            var loop = Asset<Day3LoopMechanicDefinition>("Assets/Settings/Day5/Day5BottleLoop.asset");
            B.Set(loop, "id", "day5-bottle-loop"); B.Set(loop, "exclusiveChannel", "grade"); B.Set(loop, "worldDelay", 3f); B.Set(loop, "bottleCapacity", 2);
            var loadout = Asset<CharacterLoadout>(LoadoutPath);
            var src = new SerializedObject(day3); var so = new SerializedObject(loadout);
            var skills = so.FindProperty("skills"); var from = src.FindProperty("skills"); skills.arraySize = from.arraySize;
            for (int i = 0; i < from.arraySize; i++) skills.GetArrayElementAtIndex(i).objectReferenceValue = from.GetArrayElementAtIndex(i).objectReferenceValue;
            var mechanics = so.FindProperty("mechanics"); mechanics.arraySize = 1; mechanics.GetArrayElementAtIndex(0).objectReferenceValue = loop;
            so.FindProperty("manageAirJump").boolValue = src.FindProperty("manageAirJump").boolValue;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(loop); EditorUtility.SetDirty(loadout); AssetDatabase.SaveAssets();
        }

        // Web Day 4 tier-1 body: only its top is solid; running or jumping into its side passes through (the Day3 plank blocks sides).
        public const string PlankPath = "Assets/Prefabs/Day5/Body Platform.prefab";
        private static void BuildPlank()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PlankPath));
            var go = (GameObject)PrefabUtility.InstantiatePrefab(B.BodyPrefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.GetComponent<PlatformEffector2D>().surfaceArc = 120f;
            PrefabUtility.SaveAsPrefabAsset(go, PlankPath);
            UnityEngine.Object.DestroyImmediate(go);
        }

        private static GameObject BuildThrowBody()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ThrowBodyPath));
            var go = new GameObject("Throw Body");
            var box = go.AddComponent<BoxCollider2D>(); box.isTrigger = true; box.size = new Vector2(84f / 64f, 22f / 64f);
            go.AddComponent<Day5ThrowBody>();
            // Web: a body is also a platform to land on from above (landing on a tier-2 body is what throws you).
            var top = new GameObject("Top"); top.transform.SetParent(go.transform, false);
            var lid = top.AddComponent<BoxCollider2D>(); lid.size = new Vector2(84f / 64f, 0.06f); lid.offset = new Vector2(0f, 11f / 64f - 0.03f); lid.usedByEffector = true;
            var effector = top.AddComponent<PlatformEffector2D>(); effector.useOneWay = true; effector.surfaceArc = 120f;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Day3/Objects/body.png");
            var visual = new GameObject("Visual"); visual.transform.SetParent(go.transform, false); visual.transform.localPosition = new Vector2(0f, -0.17f);
            var sr = visual.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sharedMaterial = B.SpriteMaterial; sr.sortingOrder = 25; sr.color = new Color(1f, 0.72f, 0.36f);
            if (sprite != null) visual.transform.localScale = Vector3.one * (1.75f / sprite.bounds.size.x);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, ThrowBodyPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject Banner()
        {
            var canvasObject = new GameObject("Day5 Complete", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var go = new GameObject("Text"); go.transform.SetParent(canvasObject.transform, false);
            var text = go.AddComponent<Text>();
            text.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Naikai/NaikaiFont-Regular.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 48; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white; text.text = "捷運站 4-1～4-20 完成";
            var rt = text.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            canvasObject.SetActive(false);
            return canvasObject;
        }
    }
}
