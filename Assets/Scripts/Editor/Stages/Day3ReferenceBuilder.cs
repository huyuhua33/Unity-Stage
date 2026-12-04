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
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OverMyDeadBody.Editor
{
    public static class Day3ReferenceBuilder
    {
        public const float GlassInset = 12f / 64f, GlassHeight = 24f / 64f;
        public const string DataPath = "Assets/Settings/Day3/Day3Reference.json";
        public const string ScenePath = "Assets/Scenes/Day3.unity";
        private const string FirstFactoryRoom = "L3-11";
        private const string Root = "Assets/Prefabs/Day3/ReferenceRooms";
        private const string Settings = "Assets/Settings/Day3/";
        private const float T = Day3Room.TileSize;
        private static Sprite white, glass;
        private static Material material;
        private static GameObject bottlePrefab, bodyPrefab;

        [MenuItem("Over My Dead Body/Day 3/Build Video Reference Route")]
        public static string Build()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes before rebuilding both days.");
            InitializeBuild();
            var definitions = ReadRoute();
            BuildAbilityPrefabs();
            CharacterLoadout loadout = BuildLoadout();
            string warehouse = BuildScene(GameStage.Day3, definitions.Take(11), loadout);
            string factory = BuildScene(GameStage.Day4, definitions.Skip(11), loadout);
            GameFlowInstaller.Install();
            AssetDatabase.SaveAssets();
            string report = warehouse + Environment.NewLine + factory;
            Directory.CreateDirectory("verification/day3-reference");
            File.WriteAllText("verification/day3-reference/build-report.txt", report);
            Debug.Log(report);
            return report;
        }

        [MenuItem("Over My Dead Body/Day 4/Rebuild Factory")]
        public static string BuildFactory()
        {
            InitializeBuild();
            string path = GameStages.Path(GameStage.Day4);
            Scene previousFactory = SceneManager.GetSceneByPath(path);
            bool reopenFactory = previousFactory.isLoaded;
            if (reopenFactory && previousFactory.isDirty)
                throw new InvalidOperationException("Save the open Day4 scene before rebuilding it.");
            var definitions = ReadRoute();
            var loadout = AssetDatabase.LoadAssetAtPath<CharacterLoadout>(Settings + "Day3Loadout.asset");
            bottlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Day3/Anchor Bottle.prefab");
            bodyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Day3/Body Platform.prefab");
            if (loadout == null || bottlePrefab == null || bodyPrefab == null)
                throw new InvalidDataException("The factory requires the shared Day3 loadout, bottle and body prefabs.");

            Scene previousActive = SceneManager.GetActiveScene();
            bool factoryWasActive = previousActive == previousFactory;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                if (reopenFactory)
                    EditorSceneManager.CloseScene(previousFactory, true);
                string report = BuildScene(GameStage.Day4, definitions.Skip(11), loadout, scene);
                AssetDatabase.SaveAssets();
                return report;
            }
            finally
            {
                if (reopenFactory && scene.path != path)
                {
                    Scene restoredFactory = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    if (factoryWasActive)
                        previousActive = restoredFactory;
                }
                else if (factoryWasActive)
                    previousActive = scene;
                if (previousActive.isLoaded)
                    SceneManager.SetActiveScene(previousActive);
                if (!reopenFactory || scene.path != path)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        // Day5 (web Day 4 metro) reuses these rooms with the shared Day3 bottle and body prefabs.
        internal static void PrepareShared()
        {
            InitializeBuild();
            bottlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Day3/Anchor Bottle.prefab");
            bodyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Day3/Body Platform.prefab");
            if (bottlePrefab == null || bodyPrefab == null) throw new InvalidDataException("Day5 requires the shared Day3 bottle and body prefabs.");
        }
        internal static GameObject BodyPrefab => bodyPrefab;
        internal static Material SpriteMaterial => material;

        private static void InitializeBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before rebuilding the rooms.");
            Directory.CreateDirectory(Root);
            AssetDatabase.Refresh();
            white = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Day3/Placeholder/white.png");
            glass = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/StageOne/Objects/Glass/玻璃200.png");
            if (white == null || glass == null) throw new InvalidDataException("Existing Day3/office sprites are missing.");
            material = AssetDatabase.LoadAssetAtPath<Material>(Settings + "Day3Sprites.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
                AssetDatabase.CreateAsset(material, Settings + "Day3Sprites.mat");
            }
        }

        private static JObject[] ReadRoute()
        {
            JObject map = JObject.Parse(File.ReadAllText(DataPath))["maps"].Children<JObject>().Single();
            var definitions = map["rooms"].Children<JObject>().ToArray();
            if (!definitions.Select(definition => (string)definition["id"]).SequenceEqual(
                    Enumerable.Range(0, 21).Select(index => $"L3-{index}")))
                throw new InvalidDataException("The reference route must contain L3-0 through L3-20 in order.");
            return definitions;
        }

        private static string BuildScene(GameStage stage, IEnumerable<JObject> definitions, CharacterLoadout loadout, Scene scene = default)
        {
            string path = GameStages.Path(stage);
            if (!scene.IsValid())
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mapRoot = new GameObject(GameStages.Label(stage));
            var level = mapRoot.AddComponent<LevelWorldState>();
            var roomEntries = new List<Day3Route.Room>();

            var rooms = definitions.Select(definition => BuildRoom(stage, definition)).ToArray();
            foreach (GameObject temporaryRoom in rooms)
            {
                string roomPath = $"{Root}/{temporaryRoom.name}.prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temporaryRoom, roomPath);
                if (prefab == null)
                    throw new IOException("Could not save " + roomPath);
                UnityEngine.Object.DestroyImmediate(temporaryRoom);
                var room = (GameObject)PrefabUtility.InstantiatePrefab(prefab, mapRoot.transform);
                var data = room.GetComponent<Day3Room>();
                room.transform.position = new Vector3(data.at.x * 20f, -data.at.y * 11.25f, 0f);
                roomEntries.Add(new Day3Route.Room { data = data, spawn = room.transform.Find("Spawn") });
            }
            GameObject runner = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab"));
            runner.name = $"Runner · {stage} Body Ability";
            runner.transform.position = roomEntries[0].spawn.position;
            var actor = runner.GetComponent<CharacterAbilityController>();
            Set(actor, "initialLoadout", loadout);
            var bodies = runner.AddComponent<Day3BodyController>();
            Set(bodies, "bodyPrefab", bodyPrefab);
            // Movement and jump tuning live on Runner.prefab so every day shares one protagonist.
            var motor = runner.GetComponent<PlatformerMotor>();

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.625f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.14f, 0.16f, 0.2f);
            Vector3 firstRoomCenter = roomEntries[0].data.transform.position + (Vector3)(Day3Room.Size * 0.5f);
            camera.transform.position = new Vector3(firstRoomCenter.x, firstRoomCenter.y, -10f);
            var roomCamera = cameraObject.AddComponent<RoomCameraController>();
            roomCamera.Configure(runner.transform, roomEntries.Select(r => new RoomCameraController.RoomFrame(r.data.id,
                r.data.transform, new Rect(Vector2.zero, Day3Room.Size), r.data.at)).ToArray());

            var banner = BuildCompletionBanner(stage);
            SharedWorldInstaller.AddStatusHud(scene);
            var progress = runner.AddComponent<LevelProgressController>();
            Set(progress, "start", roomEntries[0].spawn);
            Set(progress, "fallLimit", -2f);
            Set(progress, "completionBanner", banner);
            Set(progress, "levelCamera", roomCamera);
            var route = runner.AddComponent<Day3Route>();
            Set(route, "roomCamera", roomCamera);
            var so = new SerializedObject(route);
            var list = so.FindProperty("rooms"); list.arraySize = roomEntries.Count;
            for (int i = 0; i < roomEntries.Count; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("data").objectReferenceValue = roomEntries[i].data;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("spawn").objectReferenceValue = roomEntries[i].spawn;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener(Event(progress, "onRespawn"), route.ResetCurrentRoom);
            Set(level, "character", actor);
            foreach (StageFallingLight light in mapRoot.GetComponentsInChildren<StageFallingLight>(true)) Set(light, "player", motor);
            BuildAudio(motor);
            LevelMusicInstaller.EnsureScene(scene);
            SimpleGameMenuInstaller.EnsureScene(scene, stage.ToString());
            if (stage == GameStage.Day3) StoryNarrativeInstaller.InstallDay3InScene(scene);
            if (stage == GameStage.Day4) GameFlowInstaller.ConfigureLink(scene, stage, GameStage.Day5);
            if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Could not save " + path);
            return $"{stage} reference built: {roomEntries.Count} rooms, {mapRoot.GetComponentsInChildren<Day3AnchorBottle>(true).Length} bottle anchors, " +
                $"{mapRoot.GetComponentsInChildren<Day3Collectible>(true).Length} collectibles. All visual sources already existed in Assets.";
        }

        private static CharacterLoadout BuildLoadout()
        {
            var loop = Asset<Day3LoopMechanicDefinition>("BottleLoop");
            Set(loop, "id", "day3-bottle-loop"); Set(loop, "exclusiveChannel", "grade");
            Set(loop, "bottleCapacity", 1);
            var skill = Asset<Day3BodySkillDefinition>("LeaveBody");
            Set(skill, "id", "day3-body"); Set(skill, "displayName", "留身體／收回");
            Set(skill, "inputAction", "Shadow"); // J, as in the web build (K is the fart) Set(skill, "oncePerAirborne", false);
            WebAbilityInstaller.InstallInputActions();
            var sharedSkill = AssetDatabase.LoadAssetAtPath<SequenceSkillDefinition>(WebAbilityInstaller.Root + "/DrunkShadow.asset");
            if (sharedSkill == null) throw new InvalidOperationException("Install the shared character skills before building Day3.");
            var loadout = Asset<CharacterLoadout>("Day3Loadout");
            var so = new SerializedObject(loadout);
            // Web day 3: J leaves the body and K farts; the shared drunk-shadow chain is not part of this day.
            var skills = so.FindProperty("skills"); skills.arraySize = 1;
            skills.GetArrayElementAtIndex(0).objectReferenceValue = skill;
            var mechanics = so.FindProperty("mechanics"); mechanics.arraySize = 1; mechanics.GetArrayElementAtIndex(0).objectReferenceValue = loop;
            so.FindProperty("manageAirJump").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(loadout);
            return loadout;
        }
        private static TAsset Asset<TAsset>(string name) where TAsset : ScriptableObject
        {
            string path = Settings + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<TAsset>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<TAsset>(); AssetDatabase.CreateAsset(asset, path); return asset;
        }
        private static void BuildAbilityPrefabs()
        {
            var body = new GameObject("Body Platform", typeof(Day3BodyPlank));
            var box = body.AddComponent<BoxCollider2D>(); box.size = new Vector2(1.3125f, 0.34375f); box.usedByEffector = true;
            body.AddComponent<PlatformEffector2D>().useOneWay = true;
            var fallen = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Characters/Protagonist/Fall/fall_8.png");
            // The last frame keeps the source canvas padding below Jim's visible silhouette.
            var visual = Sprite(body.transform, "Visual", fallen, new Vector2(0f, 0.47f), 1.75f);
            visual.sortingOrder = 25;
            bodyPrefab = PrefabUtility.SaveAsPrefabAsset(body, "Assets/Prefabs/Day3/Body Platform.prefab");
            UnityEngine.Object.DestroyImmediate(body);
            var bottle = new GameObject("Anchor Bottle");
            var trigger = bottle.AddComponent<BoxCollider2D>(); trigger.isTrigger = true;
            trigger.size = new Vector2(0.38f, 0.65f); trigger.offset = new Vector2(0f, 0.3f);
            visual = Sprite(bottle.transform, "Visual", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Props/Beer.png"), Vector2.zero, 0.34f);
            visual.transform.localScale = Vector3.one * (T / visual.sprite.bounds.size.y);
            var anchor = bottle.AddComponent<Day3AnchorBottle>();
            Set(anchor, "visual", visual); Set(anchor, "fullSprite", visual.sprite);
            bottlePrefab = PrefabUtility.SaveAsPrefabAsset(bottle, "Assets/Prefabs/Day3/Anchor Bottle.prefab");
            UnityEngine.Object.DestroyImmediate(bottle);
        }
        internal static GameObject BuildRoom(GameStage stage, JObject definition)
        {
            string id = (string)definition["id"];
            string[] rows = definition["tiles"].Values<string>().ToArray();
            if (rows.Length != 18 || rows.Any(row => row.Length != 32)) throw new InvalidDataException(id + " must be 32 × 18.");
            string[] overlay = definition["stages"]?["1"]?.Values<string>().ToArray();
            var root = new GameObject("Room " + id);
            var data = root.AddComponent<Day3Room>();
            data.id = id; data.roomName = (string)definition["name"]; data.theme = (string)definition["theme"];
            data.at = new Vector2Int((int)definition["at"][0], (int)definition["at"][1]);
            data.keepExitGatesOpenOnReturn = (bool?)definition["keepExitGatesOpenOnReturn"] ?? false;
            data.staticLayers = Child(root.transform, "Static");
            data.soberLayers = Child(root.transform, "Sober");
            data.drunkLayers = Child(root.transform, "Drunk");
            string source = (string)definition["background"];
            bool painted = !string.IsNullOrEmpty(source);
            if (painted)
            {
                string filename = Path.GetFileNameWithoutExtension(source);
                var background = Sprite(root.transform, "Existing Room Artwork", AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Day3/Maps/{filename}.png"), Vector2.zero);
                background.sortingOrder = -100;
            }
            else
            {
                Rectangle(root.transform, "Backdrop", new Vector2(10f, 5.625f), Day3Room.Size, new Color(0.145f, 0.165f, 0.2f), -100);
            }
            var sensors = new List<Day3Circuit.Sensor>(); var gates = new List<Day3Circuit.Gate>();
            bool hasSpawn = false;
            for (int r = 0; r < 18; r++)
            for (int x = 0; x < 32;)
            {
                char sober = rows[r][x];
                char drunk = Overlay(sober, overlay, r, x);
                if (sober == drunk)
                {
                    int width = 1;
                    if ("#=<>S^gGFf~".Contains(sober))
                        while (x + width < 32 && rows[r][x + width] == sober && Overlay(sober, overlay, r, x + width) == sober &&
                            (int?)definition["groups"]?[$"{x + width},{r}"] == (int?)definition["groups"]?[$"{x},{r}"]) width++;
                    Place(data.staticLayers.transform, sober, x, r, width, painted, rows, definition, sensors, gates);
                    x += width;
                }
                else
                {
                    int width = 1;
                    if (stage == GameStage.Day4 && "#^~.".Contains(sober) && "#^~.".Contains(drunk))
                        while (x + width < Day3Room.Columns && rows[r][x + width] == sober &&
                            Overlay(sober, overlay, r, x + width) == drunk) width++;
                    PlaceVariant(data.soberLayers.transform, sober, x, r, width, false, painted, rows, definition, sensors, gates);
                    PlaceVariant(data.drunkLayers.transform, drunk, x, r, width, true, painted, rows, definition, sensors, gates);
                    x += width;
                }
            }
            for (int r = 0; r < 18; r++)
            for (int x = 0; x < 32; x++)
                if (rows[r][x] == 'P')
                {
                    var spawn = Child(root.transform, "Spawn");
                    spawn.transform.localPosition = new Vector2((x + 0.5f) * T, (17 - r) * T + 0.77f);
                    hasSpawn = true;
                }
            if (!hasSpawn) throw new InvalidDataException(id + " needs one P spawn.");
            if (sensors.Count > 0 || gates.Count > 0)
            {
                var circuit = root.AddComponent<Day3Circuit>(); var so = new SerializedObject(circuit);
                var array = so.FindProperty("sensors"); array.arraySize = sensors.Count;
                for (int i = 0; i < sensors.Count; i++)
                {
                    array.GetArrayElementAtIndex(i).FindPropertyRelative("field").objectReferenceValue = sensors[i].field;
                    array.GetArrayElementAtIndex(i).FindPropertyRelative("group").intValue = sensors[i].group;
                }
                array = so.FindProperty("gates"); array.arraySize = gates.Count;
                for (int i = 0; i < gates.Count; i++)
                {
                    array.GetArrayElementAtIndex(i).FindPropertyRelative("content").objectReferenceValue = gates[i].content;
                    array.GetArrayElementAtIndex(i).FindPropertyRelative("bridge").boolValue = gates[i].bridge;
                    array.GetArrayElementAtIndex(i).FindPropertyRelative("group").intValue = gates[i].group;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (!painted)
            {
                for (int x = 0; x <= 32; x++) Rectangle(root.transform, "Grid", new Vector2(x * T, 5.625f), new Vector2(0.012f, 11.25f), new Color(0.08f, 0.1f, 0.14f, 0.26f), 1);
                for (int y = 0; y <= 18; y++) Rectangle(root.transform, "Grid", new Vector2(10f, y * T), new Vector2(20f, 0.012f), new Color(0.08f, 0.1f, 0.14f, 0.26f), 1);
            }
            foreach (JProperty exit in ((JObject)definition["exits"]).Properties())
            {
                string side = exit.Name;
                data.exits.Add(new Day3Room.Exit { side = side, target = (string)exit.Value });
                Vector2 size = side == "left" || side == "right" ? new Vector2(0.14f, 11.25f) : new Vector2(20f, 0.14f);
                Vector2 position = side switch { "left" => new Vector2(0.03f, 5.625f), "right" => new Vector2(19.97f, 5.625f), "top" => new Vector2(10f, 11.22f), _ => new Vector2(10f, 0.03f) };
                JToken settings = definition["exitSettings"]?[side];
                if (settings?["rect"] is JArray rect && rect.Count == 4)
                {
                    position = new Vector2((float)rect[0], (float)rect[1]);
                    size = new Vector2((float)rect[2], (float)rect[3]);
                }
                var go = Child(root.transform, side + " Exit"); go.transform.localPosition = position;
                var trigger = go.AddComponent<BoxCollider2D>(); trigger.size = size; trigger.isTrigger = true;
                var portal = go.AddComponent<Day3RoomExit>(); Set(portal, "fromRoom", id); Set(portal, "targetRoom", (string)exit.Value ?? ""); Set(portal, "side", side);
                Set(portal, "cutCamera", (bool?)settings?["cutCamera"] ?? false);
            }
            if (id == FirstFactoryRoom)
            {
                var wall = Child(root.transform, "Factory Entrance Boundary");
                wall.transform.localPosition = new Vector2(0.03f, Day3Room.Size.y * 0.5f);
                wall.AddComponent<BoxCollider2D>().size = new Vector2(0.14f, Day3Room.Size.y);
            }
            if (stage == GameStage.Day4)
                new Day4RoomArt(material, int.Parse(id.Substring(3))).Apply(data);
            else if (data.theme == "metro")
                { } // Day5Builder dresses it once its carts and trains are in.
            else
                Day3RoomArt.Apply(data);
            Day3CheckpointInstaller.Apply(root.transform.Find("Spawn"));
            return root;
        }
        // '_' (web Day 4) takes the cell's terrain away while drunk; things standing there (bottles, bins, chairs, carts) stay.
        private static char Overlay(char sober, string[] overlay, int r, int x) => overlay == null || overlay[r][x] == '.' ? sober : overlay[r][x] == '_' ? ("DBPRrME".IndexOf(sober) >= 0 ? sober : '.') : overlay[r][x];
        private static void PlaceVariant(Transform parent, char c, int x, int r, int width, bool drunk, bool painted, string[] rows, JObject definition, List<Day3Circuit.Sensor> sensors, List<Day3Circuit.Gate> gates)
        {
            if (c == '.') return;
            var observer = Child(parent, $"{(drunk ? "Drunk" : "Sober")} {c} ({x},{r})");
            var content = Child(observer.transform, "Content");
            Place(content.transform, c, x, r, width, painted, rows, definition, sensors, gates);
            var state = observer.AddComponent<WorldStageObject>();
            Set(state, "content", content); Set(state, "minimumGrade", drunk ? 1 : 0); Set(state, "maximumGrade", drunk ? 1 : 0);
            if ((float?)definition["soberTransitionDelays"]?[$"{x},{r}"] is float delay)
                Set(state, "soberTransitionDelay", delay);
            content.SetActive(!drunk);
        }
        private static void Place(Transform parent, char c, int x, int r, int width, bool painted, string[] rows, JObject definition, List<Day3Circuit.Sensor> sensors, List<Day3Circuit.Gate> gates)
        {
            if (c == '.' || c == 'P') return;
            Vector2 bottom = new Vector2((x + width * 0.5f) * T, (17 - r) * T);
            Vector2 center = bottom + Vector2.up * T * 0.5f;
            string name = $"{c} ({x},{r})";
            string theme = (string)definition["theme"];
            // Web "groups": { "x,y": n } pairs sensors with doors; anything unlisted is group 0.
            int group = (int?)definition["groups"]?[$"{x},{r}"] ?? 0;
            // Metro timed door (web Day 4 'Z'): a column of Z is one door, open (passable) then shut on its column's beat.
            // Built as one shutter whose housing sits just above the column and whose steel spans the whole column.
            if (c == 'Z' && theme == "metro")
            {
                if (r > 0 && rows[r - 1][x] == 'Z') return;
                int span = 1; while (r + span < 18 && rows[r + span][x] == 'Z') span++;
                var housing = Child(parent, name); housing.transform.localPosition = center + Vector2.up * T;
                BuildShutter(housing.transform, rows, x, r, definition, span);
                return;
            }
            if ("#=<>SgG~Z".Contains(c))
            {
                bool oneWay = c == '='; bool gate = c == 'G' || c == 'g';
                var go = Child(parent, name); go.transform.localPosition = oneWay ? bottom + Vector2.up * T * 0.9f : center;
                var box = go.AddComponent<BoxCollider2D>(); box.size = new Vector2(width * T, oneWay ? T * 0.12f : T);
                if (oneWay)
                {
                    box.usedByEffector = true; var effector = go.AddComponent<PlatformEffector2D>(); effector.useOneWay = true;
                    // Metro: a 180° arc still stops a runner riding a train roof into the ledge's edge (web ledges never block sideways).
                    if (theme == "metro") effector.surfaceArc = 170f;
                }
                Color color = c == '~' ? new Color(0.91f, 0.66f, 0.23f) : c == 'Z' ? new Color(0.29f, 0.32f, 0.38f) : c == 'G' || c == 'g' ? new Color(0.3f, 0.82f, 0.75f) : c == 'S' ? new Color(0.66f, 0.38f, 0.73f) : c == '>' || c == '<' ? new Color(0.37f, 0.48f, 0.61f) : c == '=' ? new Color(0.75f, 0.8f, 0.88f) : new Color(0.44f, 0.47f, 0.52f);
                if (!painted || gate || c == '~' || c == 'Z') Rectangle(go.transform, "Surface", Vector2.zero, box.size - Vector2.one * 0.014f, color, 0);
                if (c == '>' || c == '<')
                {
                    var surface = go.AddComponent<PlatformSurface2D>(); Set(surface, "beltSpeed", c == '>' ? 2.8125f : -2.8125f);
                    if (!painted) Rectangle(go.transform, "Belt", new Vector2(0f, T * 0.44f), new Vector2(width * T, 0.045f), new Color(0.65f, 0.76f, 0.88f), 1);
                }
                if (c == 'S') go.AddComponent<Day3Bounce>();
                if (c == '~') go.AddComponent<SlickSurface2D>();
                if (c == 'Z') BuildShutter(go.transform, rows, x, r, definition);
                if (gate) gates.Add(new Day3Circuit.Gate { content = go, bridge = c == 'g', group = group });
                return;
            }
            if (c == '^' || c == 'F' || c == 'f')
            {
                var go = Child(parent, c == '^' ? "Glass " + name : "Embers " + name);
                go.transform.localPosition = bottom + Vector2.up * 0.12f;
                if (c == 'f')
                {
                    go.transform.localPosition += Vector3.up * T;
                    var floor = Child(parent, "Scorched Floor " + name); floor.transform.localPosition = center;
                    floor.AddComponent<BoxCollider2D>().size = new Vector2(width * T, T);
                    Rectangle(floor.transform, "Surface", Vector2.zero, new Vector2(width * T, T), new Color(0.37f, 0.39f, 0.43f), 0);
                }
                var box = go.AddComponent<BoxCollider2D>(); box.isTrigger = true; box.size = new Vector2(width * T - 0.04f, 0.2f);
                // Web glass: only the lower 24 px of a tile, 6 px in from each side, against the body shrunk 6 px a side.
                // (Metro: the runner's 6 px a side comes off the glass, since his own collider is not shrunk.)
                if (c == '^') { box.size = new Vector2(width * T - (GlassInset + (theme == "metro" ? 6f / 64f : 0f)) * 2f, GlassHeight); box.offset = new Vector2(0f, GlassHeight * 0.5f - 0.12f); }
                var visual = Sprite(go.transform, "Existing Glass", glass, new Vector2(0f, -0.13f), width * T);
                visual.transform.localScale = Vector3.one;
                visual.drawMode = SpriteDrawMode.Sliced;
                visual.size = new Vector2(width * T, 0.32f);
                visual.sortingOrder = 4; if (painted && c == '^') visual.enabled = false;
                if (c == '^') { go.AddComponent<Day3Danger>(); if (theme == "metro") go.AddComponent<Day5Breakable>(); }
                else { var flame = go.AddComponent<Day3Flame>(); Set(flame, "visual", visual); Set(flame, "phase", x * 0.13f); }
                return;
            }
            if (c == 'H')
            {
                var go = Child(parent, "Sensor " + name); go.transform.localPosition = center;
                var box = go.AddComponent<BoxCollider2D>(); box.isTrigger = true; box.size = Vector2.one * T;
                Rectangle(go.transform, "Sensor Field", Vector2.zero, Vector2.one * T, new Color(0.25f, 0.83f, 0.75f, 0.28f), 3);
                sensors.Add(new Day3Circuit.Sensor { field = box, group = group }); return;
            }
            if (c == 'V')
            {
                var go = Child(parent, "Light Beam " + name); go.transform.localPosition = bottom;
                Rectangle(go.transform, "Fixture", Vector2.up * T * 0.5f, new Vector2(T, T), new Color(0.28f, 0.32f, 0.38f), 5);
                Rectangle(go.transform, "Red LED", Vector2.up * T * 0.5f, Vector2.one * 0.13f, new Color(1f, 0.28f, 0.3f), 6);
                var ray = Rectangle(go.transform, "Beam", Vector2.zero, new Vector2(0.06f, T), new Color(1f, 0.88f, 0.4f), 6);
                var beam = go.AddComponent<Day3Beam>(); Set(beam, "ray", ray); Set(beam, "maximumLength", (18 - r) * T); return;
            }
            if (c == '*')
            {
                var go = Child(parent, "Cocktail " + name); go.transform.localPosition = center;
                var box = go.AddComponent<BoxCollider2D>(); box.isTrigger = true; box.size = Vector2.one * 0.55f;
                var icon = Rectangle(go.transform, "Glass", Vector2.zero, Vector2.one * 0.25f, new Color(1f, 0.54f, 0.68f), 20);
                icon.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                Rectangle(go.transform, "Stem", new Vector2(0f, -0.25f), new Vector2(0.035f, 0.25f), Color.white, 20);
                var cap = go.AddComponent<Day3Collectible>(); Set(cap, "visual", icon); return;
            }
            if (c == 'L')
            {
                var go = Child(parent, "Falling Sign " + name); go.transform.localPosition = center;
                var renderer = go.AddComponent<SpriteRenderer>(); renderer.sprite = white; renderer.sharedMaterial = material;
                renderer.drawMode = SpriteDrawMode.Sliced; renderer.size = new Vector2(1.125f, 0.3f); renderer.color = new Color(1f, 0.79f, 0.2f); renderer.sortingOrder = 10;
                var box = go.AddComponent<BoxCollider2D>(); box.isTrigger = true; box.size = renderer.size;
                var danger = go.AddComponent<Day3Danger>(); Set(danger, "hazard", (int)CharacterHazardKind.Generic);
                go.AddComponent<Day3Faller>(); return;
            }
            if (c == 'D')
            {
                var bottle = (GameObject)PrefabUtility.InstantiatePrefab(bottlePrefab, parent);
                bottle.name += $" ({x},{r})";
                // Optional room-local coordinates in Unity units for bottles between grid cells.
                var position = definition["bottlePositions"]?[$"{x},{r}"];
                bottle.transform.localPosition = position == null
                    ? bottom
                    : new Vector2((float)position[0], (float)position[1]);
                return;
            }
            if (c == 'X')
            {
                // Day5 board wall: solid until a thrown Jimmy smashes it.
                var go = Child(parent, "Board Wall " + name); go.transform.localPosition = center;
                go.AddComponent<BoxCollider2D>().size = Vector2.one * T;
                Rectangle(go.transform, "Boards", Vector2.zero, Vector2.one * (T - 0.014f), new Color(0.54f, 0.35f, 0.17f), 2);
                Rectangle(go.transform, "Seam", new Vector2(0f, T * 0.12f), new Vector2(T - 0.03f, 0.045f), new Color(0.42f, 0.26f, 0.13f), 3);
                go.AddComponent<Day5Breakable>(); return;
            }
            if (c == 'E' && theme == "metro")
            {
                // Day5 third rail: the live bottom row of the metro line; kills even a thrown Jimmy.
                var go = Child(parent, "Third Rail " + name); go.transform.localPosition = center;
                var box = go.AddComponent<BoxCollider2D>(); box.isTrigger = true; box.size = new Vector2(width * T, T * 0.75f); box.offset = new Vector2(0f, -T * 0.125f);
                Rectangle(go.transform, "Rail", new Vector2(0f, -T * 0.125f), new Vector2(width * T, T * 0.75f), new Color(0.11f, 0.12f, 0.16f), 2);
                Rectangle(go.transform, "Live Edge", new Vector2(0f, T * 0.1f), new Vector2(width * T, 0.09f), new Color(0.85f, 0.7f, 0.23f), 3);
                var danger = go.AddComponent<Day3Danger>(); Set(danger, "hazard", (int)CharacterHazardKind.Electricity); return;
            }
            if (c is 'C' or 'M' or 'R' or 'r' or 'B' or 'E')
            {
                bool guard = (string)definition["patrol"] == "guard" || theme == "street";
                string prefab = c switch
                {
                    'M' or 'E' => "Cart",
                    'R' when guard => "Guard",
                    'R' or 'r' => "Swivel Chair",
                    _ => "Crumble Box"
                };
                // The metro bin: a box while sober, a bin monster while drunk (Day5Bin). Its position is its feet.
                if (c == 'B' && theme == "metro")
                {
                    var bin = Child(parent, "Bin " + name); bin.transform.localPosition = bottom;
                    bin.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                    var box = bin.AddComponent<BoxCollider2D>(); box.size = Vector2.one * T; box.offset = Vector2.up * T * 0.5f;
                    var visual = Child(bin.transform, "Body");
                    Rectangle(visual.transform, "Bin", Vector2.up * T * 0.5f, Vector2.one * (T - 0.014f), new Color(0.36f, 0.42f, 0.33f), 2);
                    var legs = Child(visual.transform, "Legs");
                    Rectangle(legs.transform, "Leg", new Vector2(-0.14f, -0.05f), new Vector2(0.06f, 0.12f), new Color(0.2f, 0.22f, 0.18f), 1);
                    Rectangle(legs.transform, "Leg", new Vector2(0.14f, -0.05f), new Vector2(0.06f, 0.12f), new Color(0.2f, 0.22f, 0.18f), 1);
                    Rectangle(legs.transform, "Eye", new Vector2(-0.1f, T * 0.62f), new Vector2(0.07f, 0.07f), new Color(1f, 0.3f, 0.25f), 4);
                    Rectangle(legs.transform, "Eye", new Vector2(0.1f, T * 0.62f), new Vector2(0.07f, 0.07f), new Color(1f, 0.3f, 0.25f), 4);
                    var monster = bin.AddComponent<Day5Bin>();
                    Set(monster, "room", parent.GetComponentInParent<Day3Room>()); Set(monster, "startDirection", (int?)definition["trashDir"] ?? -1);
                    Set(monster, "visual", visual.transform); Set(monster, "legs", legs);
                    return;
                }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Day3/{prefab}.prefab"), parent);
                instance.name = prefab + $" ({x},{r})"; instance.transform.localPosition = bottom;
                foreach (var renderer in instance.GetComponentsInChildren<SpriteRenderer>(true)) renderer.sharedMaterial = material;
                if (c == 'M')
                {
                    float speed = ((float?)definition["cartSpeed"] ?? 120f) / 64f;
                    ConfigureCart(instance.GetComponent<ShuttlePlatform2D>(), rows, x, r, speed);
                }
                if (c == 'E')
                {
                    instance.name = $"Lift ({x},{r})";
                    instance.transform.localPosition += Vector3.right * (T * 0.5f);
                    var lift = instance.GetComponent<ShuttlePlatform2D>();
                    Set(lift, "vertical", true);
                    Set(lift, "speed", 2f);
                    Set(lift, "rightTravel", 5f);
                }
                if (c is 'R' or 'r')
                {
                    UnityEngine.Object.DestroyImmediate(instance.GetComponent<ShuttlePlatform2D>());
                    var patrol = instance.AddComponent<Day3Patrol>(); Set(patrol, "visual", instance.transform.Find("Visual"));
                }
                return;
            }
            throw new InvalidDataException($"Unsupported Day3 tile '{c}' in {definition["id"]}.");
        }
        // Web shutter: steel 6 px in from each side, hanging from the housing to the first solid tile below.
        private static void BuildShutter(Transform housing, string[] rows, int x, int r, JObject definition, int span = -1)
        {
            int below = r + 1; while (below < 18 && Solid.IndexOf(rows[below][x]) < 0) below++;
            if (span > 0) below = r + span + 1; // metro door: the housing is the cell above, the steel spans the column
            var go = Child(housing, "Shutter"); go.transform.localPosition = Vector3.down * T * 0.5f;
            var slab = go.AddComponent<BoxCollider2D>(); slab.size = new Vector2(T - 12f / 64f, 0.01f);
            var steel = Rectangle(go.transform, "Steel", Vector2.zero, slab.size, new Color(0.6f, 0.64f, 0.7f), 6);
            Rectangle(housing, "Lip", new Vector2(0f, -T * 0.5f + 4f / 64f), new Vector2(T - 6f / 64f, 8f / 64f), new Color(0.6f, 0.64f, 0.7f), 1);
            var light = Rectangle(housing, "Warning Light", new Vector2(0f, T * 0.15f), Vector2.one * 0.12f, new Color(0.55f, 0.6f, 0.68f), 2);
            var shutter = housing.gameObject.AddComponent<Day3Shutter>();
            var config = definition["shutter"] as JObject;
            Set(shutter, "open", (float?)config?["open"] ?? 1.4f); Set(shutter, "shut", (float?)config?["shut"] ?? 0.9f);
            Set(shutter, "offset", (float?)config?["offsets"]?[$"{x},{r}"] ?? 0f);
            Set(shutter, "reach", (below - r - 1) * T);
            Set(shutter, "slab", slab); Set(shutter, "steel", steel); Set(shutter, "warnLight", light);
        }
        private const string Solid = "#BC<>SGV~ZX";
        private static void ConfigureCart(ShuttlePlatform2D shuttle, string[] rows, int x, int r, float speed)
        {
            bool Free(int column) => column >= 0 && column < 32 && Solid.IndexOf(rows[r][column]) < 0;
            int left = x, right = x;
            while (Free(left - 1)) left--; while (Free(right + 1)) right++;
            Set(shuttle, "speed", speed);
            // Web: the 2-tile cart turns when its leading edge would enter a wall; a cart placed against a wall
            // overlaps it by half a tile and never comes back that far (negative travel).
            Set(shuttle, "leftTravel", (x - left - 0.5f) * T);
            Set(shuttle, "rightTravel", (right - x - 0.5f) * T);
        }
        private static GameObject BuildCompletionBanner(GameStage stage)
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Naikai/NaikaiFont-Regular.ttf");
            var canvas = new GameObject($"{stage} Completion Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = 0.5f;
            var banner = new GameObject($"{stage} Clear", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); banner.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)banner.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            banner.GetComponent<Image>().color = new Color(0.04f, 0.04f, 0.09f, 0.88f);
            string message = stage == GameStage.Day4 ? "天快亮了。\n第四天完成" : "第三天完成";
            Label(banner.transform, font, "Finish", message, new Vector2(380f, -240f), new Vector2(600f, 240f), 42);
            banner.SetActive(false);
            return banner;
        }
        private static Text Label(Transform parent, Font font, string name, string text, Vector2 position, Vector2 size, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)); go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f); rect.anchoredPosition = position; rect.sizeDelta = size;
            Text label = go.GetComponent<Text>(); label.font = font; label.text = text; label.fontSize = fontSize; label.color = Color.white; label.raycastTarget = false;
            go.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.9f); return label;
        }
        internal static void BuildAudio(PlatformerMotor motor)
        {
            var go = new GameObject("Existing Day3 Sound Effects", typeof(AudioSource), typeof(Day3Sfx));
            go.GetComponent<AudioSource>().playOnAwake = false;
            var sfx = go.GetComponent<Day3Sfx>(); var so = new SerializedObject(sfx); so.FindProperty("runner").objectReferenceValue = motor;
            var groups = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/Day3/Sfx" }).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
                .Where(clip => clip.name.Contains('-')).GroupBy(clip => clip.name.Substring(0, clip.name.LastIndexOf('-'))).ToArray();
            var cues = so.FindProperty("cues"); cues.arraySize = groups.Length;
            for (int i = 0; i < groups.Length; i++)
            {
                var cue = cues.GetArrayElementAtIndex(i); cue.FindPropertyRelative("name").stringValue = groups[i].Key; cue.FindPropertyRelative("volume").floatValue = 0.65f;
                var clips = cue.FindPropertyRelative("clips"); clips.arraySize = groups[i].Count(); int index = 0;
                foreach (var clip in groups[i]) clips.GetArrayElementAtIndex(index++).objectReferenceValue = clip;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static Sprite Art(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Day3/Objects/{name}.png");
        internal static GameObject Child(Transform parent, string name) { var go = new GameObject(name); go.transform.SetParent(parent, false); return go; }
        private static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Vector2 position, float width = 0f)
        {
            if (sprite == null) throw new InvalidDataException("Missing existing sprite: " + name);
            var go = Child(parent, name); go.transform.localPosition = position;
            var renderer = go.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sharedMaterial = material; renderer.sortingOrder = 10;
            if (width > 0f) go.transform.localScale = Vector3.one * (width / sprite.bounds.size.x);
            return renderer;
        }
        internal static SpriteRenderer Rectangle(Transform parent, string name, Vector2 position, Vector2 size, Color color, int order)
        {
            var renderer = Sprite(parent, name, white, position); renderer.drawMode = SpriteDrawMode.Sliced; renderer.size = size; renderer.color = color; renderer.sortingOrder = order; return renderer;
        }
        internal static UnityEvent Event(UnityEngine.Object target, string field) => (UnityEvent)target.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(target);
        internal static void Set(UnityEngine.Object target, string field, object value)
        {
            var so = new SerializedObject(target); SerializedProperty property = so.FindProperty(field);
            if (property == null) throw new MissingFieldException(target.GetType().Name, field);
            if (value is UnityEngine.Object obj) property.objectReferenceValue = obj;
            else if (value is bool boolean) property.boolValue = boolean;
            else if (value is int integer) property.intValue = integer;
            else if (value is float number) property.floatValue = number;
            else if (value is string text) property.stringValue = text;
            else throw new InvalidOperationException("Unsupported serialized value " + field);
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(target);
        }
    }
}
