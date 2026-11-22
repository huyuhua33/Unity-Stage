using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OverMyDeadBody.Editor
{
    public static class Day2Builder
    {
        public const string ScenePath = "Assets/Scenes/Day2.unity";
        private const string Art = "Assets/Art/Day2/";
        private const string Prefabs = "Assets/Prefabs/Day2/";
        private const string Settings = "Assets/Settings/Day2/";
        private const float Ppu = 64f;
        private static Material artMaterial;
        private static JObject layout;
        private static readonly string[] Objectives =
        {
            "跳上平台收集啤酒，觀察電線通電週期。",
            "搭車過街；碰到酒立即收集，地形稍後改變。",
            "醉態會填平長電線道路，清醒則恢復。",
            "橋會隨醉態移位；搭車接上新橋。",
            "商店前留意醉漢，跳過他並觀察醉態降低的地面。",
            "二段跳跨過短電線，前往招牌長街。",
            "搭車越過招牌，二段跳避開高處電線。",
            "最後搭車穿過棚架，抵達右側巷口。"
        };

        [MenuItem("Over My Dead Body/Day 2/Build Day2 Scene")]
        public static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before building Day2.");
            if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save the open scene before building Day2.");
            layout = JObject.Parse(File.ReadAllText(Settings + "Layout.json"));
            artMaterial = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/StageOne/Presentation/Office Backgrounds.prefab")
                .GetComponentInChildren<SpriteRenderer>().sharedMaterial;
            ImportArt();
            NpcPrefabBuilder.BuildAssets();
            var loadout = BuildLoadout();
            foreach (string family in layout["hazards"].Select(h => (string)h["family"]).Distinct()) BuildHazard(family);
            BuildCart();
            BuildBeer();
            BuildBridge();
            BuildCheckpoint();
            foreach (JObject prop in layout["props"]) BuildProp(prop);
            foreach (JObject segment in layout["segments"]) BuildTerrain(segment);
            BuildBridgeStates();
            for (int i = 0; i < 8; i++) BuildRoom(i);
            BuildScene(loadout);
            AssetDatabase.SaveAssets();
            return "Built Assets/Scenes/Day2.unity: 8 street rooms, 10 reference-positioned beers, 2 NPCs, 11 electric hazards, 4 cart ferries, 3 changing roads, moving bridge, checkpoints and exit.";
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void ImportArt()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string path in Directory.GetFiles(Art, "*.png", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = Ppu;
                importer.maxTextureSize = 2048;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)(path.EndsWith("Beer.png") || path.EndsWith("MovingCart.png")
                    ? SpriteAlignment.BottomCenter : path.Contains("/UI/") ? SpriteAlignment.Center : SpriteAlignment.BottomLeft);
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }

        private static void Set(Object target, string field, object value)
        {
            var settings = new SerializedObject(target);
            var p = settings.FindProperty(field) ?? throw new InvalidOperationException(target.name + "." + field + " is missing.");
            if (value is bool b) p.boolValue = b;
            else if (value is int i) p.intValue = i;
            else if (value is float f) p.floatValue = f;
            else if (value is string s) p.stringValue = s;
            else if (value is Vector2 v) p.vector2Value = v;
            else p.objectReferenceValue = (Object)value;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        private static GameObject Child(string name, Transform parent, params Type[] components)
        {
            var go = new GameObject(name, components);
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Sprite SpriteAt(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);
        private static SpriteRenderer Picture(string name, Transform parent, string path, int order)
        {
            var visual = Child(name, parent, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            visual.sprite = SpriteAt(path);
            visual.sharedMaterial = artMaterial;
            visual.sortingOrder = order;
            return visual;
        }

        private static string Key(string name) => name.Replace(' ', '_');
        private static string TerrainPath(JObject segment) => Prefabs + "Terrain/" + Key((string)segment["name"]) + ".prefab";
        private static GameObject Instance(string path, Transform parent, Vector2 position, string name = null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), parent.gameObject.scene);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            if (name != null) instance.name = name;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            return instance;
        }

        private static void Prefab(string path, Action<GameObject> build)
        {
            Folder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            SceneManager.MoveGameObjectToScene(root, scene);
            try
            {
                build(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static CharacterLoadout BuildLoadout()
        {
            Folder(Settings.TrimEnd('/'));
            string gradePath = Settings + "Day2DrunkGrade.asset", loadoutPath = Settings + "Day2Loadout.asset";
            if (!File.Exists(gradePath)) AssetDatabase.CopyAsset("Assets/Settings/CharacterAbilities/DrunkGrade.asset", gradePath);
            if (!File.Exists(loadoutPath)) AssetDatabase.CopyAsset("Assets/Settings/CharacterAbilities/RunnerLoadout.asset", loadoutPath);
            var grade = AssetDatabase.LoadAssetAtPath<DrunkGradeMechanicDefinition>(gradePath);
            Set(grade, "maximumGrade", 2);
            var loadout = AssetDatabase.LoadAssetAtPath<CharacterLoadout>(loadoutPath);
            var settings = new SerializedObject(loadout);
            settings.FindProperty("skills").arraySize = 0; // web day 2: K (fart) only, J does nothing
            var mechanics = settings.FindProperty("mechanics");
            for (int i = mechanics.arraySize - 1; i >= 0; i--)
            {
                var item = mechanics.GetArrayElementAtIndex(i);
                if (item.objectReferenceValue is DrunkGradeMechanicDefinition) item.objectReferenceValue = grade;
                // No free second jump: K's fart (one bottle) is the only lift in the air.
                else if (item.objectReferenceValue is AirJumpMechanicDefinition) mechanics.DeleteArrayElementAtIndex(i);
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(loadout);
            return loadout;
        }

        private static void BuildHazard(string family)
        {
            JObject first = layout["hazards"].OfType<JObject>().First(h => (string)h["family"] == family);
            Prefab(Prefabs + "Hazards/" + family + ".prefab", root =>
            {
                var visual = Picture("Electric Animation", root.transform, (string)first["off_art"], 8);
                var hitbox = root.AddComponent<BoxCollider2D>();
                float width = (float)first["width"] / Ppu, height = (float)first["height"] / Ppu;
                hitbox.size = new Vector2(Mathf.Max(0.2f, width - 0.1f), Mathf.Max(0.2f, height - 0.08f));
                hitbox.offset = new Vector2(width * 0.5f, height * 0.5f);
                hitbox.isTrigger = true;
                hitbox.enabled = false;
                var zone = root.AddComponent<LevelTrigger>();
                Set(zone, "kind", (int)LevelTrigger.Kind.Hazard);
                Set(zone, "hazard", (int)CharacterHazardKind.Electricity);
                Set(zone, "showHazardOutline", true);
                var electric = root.AddComponent<Day2ElectricHazard>();
                Set(electric, "visual", visual);
                Set(electric, "hitbox", hitbox);
                Set(electric, "unpoweredSprite", visual.sprite);
                var settings = new SerializedObject(electric);
                var frames = settings.FindProperty("frames");
                frames.arraySize = 8;
                for (int i = 0; i < 8; i++) frames.GetArrayElementAtIndex(i).objectReferenceValue = SpriteAt(Art + "Hazards/" + family + "/Frame" + (i + 1).ToString("00") + ".png");
                settings.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void PlaceHazard(JObject data, Transform parent, float originPixels)
        {
            var root = Instance(Prefabs + "Hazards/" + (string)data["family"] + ".prefab", parent,
                new Vector2(((float)data["x"] - originPixels) / Ppu, (float)data["y"] / Ppu), (string)data["name"]);
            var electric = root.GetComponent<Day2ElectricHazard>();
            Set(electric, "unpoweredSprite", SpriteAt((string)data["off_art"]));
            Set(electric, "phaseOffset", (float)data["phase"]);
            Set(electric, "powerOnWorldRestore", data["zone"].Type != JTokenType.Null);
            root.GetComponentInChildren<SpriteRenderer>().sprite = SpriteAt((string)data["off_art"]);
            PrefabUtility.RecordPrefabInstancePropertyModifications(root.GetComponentInChildren<SpriteRenderer>());

            // Size the short jump obstacles for the normal 1.72-unit jump; scale art and damage together.
            float jumpWidth = (string)data["name"] switch
            {
                "Training Wire" => 2f,
                "Raised Short Wire" => 2.1f,
                "East Street Wire" => 2.15f,
                _ => 0f
            };
            if (jumpWidth > 0f)
            {
                var hitbox = root.GetComponent<BoxCollider2D>();
                Vector3 center = root.transform.TransformPoint(hitbox.offset);
                root.transform.localScale = new Vector3(jumpWidth / hitbox.size.x, 1f, 1f);
                root.transform.position += center - root.transform.TransformPoint(hitbox.offset);
                PrefabUtility.RecordPrefabInstancePropertyModifications(root.transform);
            }
        }

        private static void OneWay(GameObject root, float width, float top)
        {
            var effector = root.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.surfaceArc = 170f; // under 180: a body moving past a side is not stopped (web: landing only)
            var box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(Mathf.Max(width - 0.03f, 0.1f), 0.14f);
            box.offset = new Vector2(width * 0.5f, top - 0.07f);
            box.usedByEffector = true;
        }

        private static void BuildProp(JObject data) => Prefab(Prefabs + "Props/" + Key((string)data["name"]) + ".prefab", root =>
        {
            Picture("Platform Art", root.transform, (string)data["art"], 12);
            // These are the filled walls/obstacles in the D2 blockout. Their
            // whole footprint blocks the player, including the sides and bottom.
            float width = ((float?)data["collision_width"] ?? (float)data["width"]) / Ppu;
            float height = ((float)data["top"] - (float)data["base"]) / Ppu;
            var box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(width, height);
            box.offset = new Vector2(width * 0.5f, height * 0.5f);
        });

        private static void BuildBridge() => Prefab(Prefabs + "Props/Bridge.prefab", root =>
        {
            Picture("Bridge Art", root.transform, Art + "Props/Bridge.png", 12);
            OneWay(root, 372f / Ppu, 48f / Ppu);
        });

        private static void BuildCart() => Prefab(Prefabs + "Props/Moving Cart.prefab", root =>
        {
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var visual = Picture("Cart Art", root.transform, Art + "Props/MovingCart.png", 20);
            visual.transform.localPosition = new Vector3(0f, -48f / Ppu, 0f);
            OneWay(root, 120f / Ppu, 0f);
            root.GetComponent<BoxCollider2D>().offset = new Vector2(0f, -0.07f);
            var shuttle = root.AddComponent<ShuttlePlatform2D>();
            Set(shuttle, "speed", 2f);
            Set(shuttle, "leftTravel", 0f);
            Set(shuttle, "rightTravel", 8f);
            Set(shuttle, "visual", visual.transform);
        });

        private static void BuildBeer() => Prefab(Prefabs + "Props/Beer Pickup.prefab", root =>
        {
            var visual = Picture("Beer Can", root.transform, NpcPrefabBuilder.BeerSpritePath, 30);
            var trigger = root.AddComponent<BoxCollider2D>();
            trigger.size = new Vector2(0.6f, 0.9f);
            trigger.offset = new Vector2(0f, 0.45f);
            trigger.isTrigger = true;
            Set(root.AddComponent<Day3Bottle>(), "visual", visual);
        });

        private static void Floors(GameObject content, JArray heights, JArray bases = null)
        {
            int index = 0;
            while (index < heights.Count)
            {
                int height = (int)heights[index], lower = bases == null ? 0 : (int)bases[index], start = index++;
                while (index < heights.Count && (int)heights[index] == height && (bases == null || (int)bases[index] == lower)) index++;
                if (height <= lower) continue;
                var box = content.AddComponent<BoxCollider2D>();
                box.size = new Vector2((index - start) * 40f / Ppu, (height - lower) / Ppu);
                box.offset = new Vector2((start + index) * 20f / Ppu, (height + lower) * 0.5f / Ppu);
            }
        }

        private static GameObject StateContent(string name, Transform parent, int minimum, int maximum)
        {
            var observer = Child(name, parent);
            var content = Child("Content", observer.transform);
            var state = observer.AddComponent<WorldStageObject>();
            Set(state, "content", content);
            Set(state, "minimumGrade", minimum);
            Set(state, "maximumGrade", maximum);
            content.SetActive(minimum == 0);
            return content;
        }

        private static void BuildTerrain(JObject data) => Prefab(TerrainPath(data), root =>
        {
            if (!(bool)data["variable"])
            {
                Picture("Terrain Art", root.transform, (string)data["sober_art"], 10);
                Floors(root, (JArray)data["sober_floor"]);
                return;
            }
            // Keep the shared lower road solid while a higher state waits for
            // the player to clear it. Only the added upper strip materialises.
            var soberHeights = (JArray)data["sober_floor"];
            var drunkHeights = (JArray)data["drunk_floor"];
            var lower = new JArray(soberHeights.Zip(drunkHeights, (a, b) => Mathf.Min((int)a, (int)b)));
            var common = Child("Permanent Lower Road", root.transform);
            string lowerArt = soberHeights.Sum(h => (int)h) <= drunkHeights.Sum(h => (int)h)
                ? (string)data["sober_art"] : (string)data["drunk_art"];
            Picture("Lower Road Art", common.transform, lowerArt, 9);
            Floors(common, lower);
            var sober = StateContent("Sober", root.transform, 0, 0);
            Picture("Terrain Art", sober.transform, (string)data["sober_art"], 10);
            Floors(sober, soberHeights, lower);
            foreach (JObject hazard in layout["hazards"].OfType<JObject>().Where(h => (string)h["zone"] == (string)data["name"]))
                PlaceHazard(hazard, sober.transform, (float)data["x"]);
            var drunk = StateContent("Drunk", root.transform, 1, 3);
            Picture("Terrain Art", drunk.transform, (string)data["drunk_art"], 10);
            Floors(drunk, drunkHeights, lower);
        });

        private static void BuildBridgeStates() => Prefab(Prefabs + "Terrain/Changing Bridge.prefab", root =>
        {
            foreach (string state in new[] { "sober", "drunk" })
            {
                bool sober = state == "sober";
                var content = StateContent(sober ? "Sober" : "Drunk", root.transform, sober ? 0 : 1, sober ? 0 : 3);
                JObject position = (JObject)layout["bridge_" + state];
                Instance(Prefabs + "Props/Bridge.prefab", content.transform,
                    new Vector2((float)position["x"] / Ppu - 60f, (float)position["y"] / Ppu));
            }
        });

        private static void BuildCheckpoint() => Prefab(Prefabs + "Flow/Checkpoint.prefab", root =>
        {
            var trigger = root.AddComponent<BoxCollider2D>();
            trigger.size = new Vector2(1.2f, 2.6f);
            trigger.offset = new Vector2(0f, 0.5f);
            trigger.isTrigger = true;
            var zone = root.AddComponent<LevelTrigger>();
            Set(zone, "kind", (int)LevelTrigger.Kind.Checkpoint);
            Set(zone, "spawn", root.transform);
        });

        private static void BuildRoom(int room) => Prefab(Prefabs + "Rooms/Street " + (room + 1).ToString("00") + ".prefab", root =>
        {
            float origin = room * 1280f;
            Picture("Skyline", root.transform, Art + "Backgrounds/R" + (room + 1).ToString("00") + "_Sky.png", -100);
            Picture("Shops", root.transform, Art + "Backgrounds/R" + (room + 1).ToString("00") + "_Buildings.png", -80);
            var terrain = Child("Terrain", root.transform).transform;
            foreach (JObject data in layout["segments"].OfType<JObject>().Where(s => (int)s["room"] == room))
                Instance(TerrainPath(data), terrain, new Vector2(((float)data["x"] - origin) / Ppu, 0f), (string)data["name"]);
            // Upper partitions are authored in the same grid as the reference.
            // Their collision leaves the lower inter-room passage open.
            foreach (JObject data in (layout["ceiling_walls"] as JArray ?? new JArray()).OfType<JObject>().Where(w => (int)w["room"] == room))
            {
                var wall = Child((string)data["name"], terrain, typeof(BoxCollider2D));
                float width = (float)data["width"] / Ppu;
                float height = ((float)data["top"] - (float)data["bottom"]) / Ppu;
                wall.transform.localPosition = new Vector2(((float)data["x"] - origin) / Ppu, (float)data["bottom"] / Ppu);
                var box = wall.GetComponent<BoxCollider2D>();
                box.size = new Vector2(width, height);
                box.offset = new Vector2(width * 0.5f, height * 0.5f);
            }
            var props = Child("Platforms and Props", root.transform).transform;
            foreach (JObject data in layout["props"].OfType<JObject>().Where(p => (float)p["x"] >= origin && (float)p["x"] < origin + 1280f))
                Instance(Prefabs + "Props/" + Key((string)data["name"]) + ".prefab", props,
                    new Vector2(((float)data["x"] - origin) / Ppu, (float)data["base"] / Ppu), (string)data["name"]);
            var hazards = Child("Electric Obstacles", root.transform).transform;
            foreach (JObject data in layout["hazards"].OfType<JObject>().Where(h => h["zone"].Type == JTokenType.Null && (float)h["x"] >= origin && (float)h["x"] < origin + 1280f))
                PlaceHazard(data, hazards, origin);
            foreach (JObject cart in layout["carts"].OfType<JObject>().Where(c => Mathf.FloorToInt((float)c["x"] / 20f) == room))
            {
                var instance = Instance(Prefabs + "Props/Moving Cart.prefab", props, new Vector2((float)cart["x"] - room * 20f, (float)cart["top"]), (string)cart["name"]);
                Set(instance.GetComponent<ShuttlePlatform2D>(), "rightTravel", (float)cart["travel"]);
                Set(instance.GetComponent<ShuttlePlatform2D>(), "speed", (float)cart["speed"]);
            }
            if (room == 3) Instance(Prefabs + "Terrain/Changing Bridge.prefab", terrain, Vector2.zero);
            if (room > 0)
            {
                var checkpoint = Instance(Prefabs + "Flow/Checkpoint.prefab", root.transform, new Vector2(0.5f, 2.02f), "Checkpoint " + (room + 1));
                Set(checkpoint.GetComponent<LevelTrigger>(), "checkpointOrder", room);
                Set(checkpoint.GetComponent<LevelTrigger>(), "nextObjective", Objectives[room]);
            }
            foreach (JObject beer in layout["beers"].OfType<JObject>().Where(b => Mathf.FloorToInt((float)b["x"] / 1280f) == room))
            {
                var pickup = Instance(Prefabs + "Props/Beer Pickup.prefab", props,
                    new Vector2(((float)beer["x"] - origin) / Ppu, (float)beer["y"] / Ppu), (string)beer["name"]);
                float scale = (float)beer["scale"];
                pickup.transform.localScale = new Vector3(scale, scale, 1f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(pickup.transform);
            }
            NpcPrefabBuilder.PopulateRoom(root, room);
        });

        private static void BuildScene(CharacterLoadout loadout)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("02 - Night Street");
            SharedWorldInstaller.EnsureLevel(root);
            for (int i = 0; i < 8; i++) Instance(Prefabs + "Rooms/Street " + (i + 1).ToString("00") + ".prefab", root.transform, new Vector2(i * 20f, 0f));
            var flow = Child("Stage Flow", root.transform).transform;
            var start = Child("Start", flow).transform;
            start.position = new Vector3(1.25f, 2.02f, 0f);
            var exit = Child("Street Exit", flow, typeof(BoxCollider2D), typeof(LevelTrigger));
            exit.transform.position = new Vector3(159f, 2.2f, 0f);
            exit.GetComponent<BoxCollider2D>().isTrigger = true;
            exit.GetComponent<BoxCollider2D>().size = new Vector2(1.2f, 3f);
            Set(exit.GetComponent<LevelTrigger>(), "kind", (int)LevelTrigger.Kind.Exit);
            foreach (float x in new[] { -0.25f, 160.25f })
            {
                var wall = Child(x < 0 ? "West Boundary" : "East Boundary", flow, typeof(BoxCollider2D));
                wall.transform.position = new Vector3(x, 5.625f, 0f);
                wall.GetComponent<BoxCollider2D>().size = new Vector2(0.5f, 11.25f);
            }
            Folder(Prefabs + "Assemblies");
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, Prefabs + "Assemblies/Night Street.prefab", InteractionMode.AutomatedAction);

            var runner = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab"), scene);
            Set(runner.GetComponent<CharacterAbilityController>(), "initialLoadout", loadout);
            foreach (var visual in runner.GetComponentsInChildren<SpriteRenderer>(true))
            {
                visual.sortingOrder = 50;
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(runner.GetComponent<CharacterAbilityController>());
            runner.name = "Runner";
            runner.transform.position = start.position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(runner.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(runner);
            var character = runner.GetComponent<CharacterAbilityController>();
            foreach (var state in root.GetComponentsInChildren<WorldStageObject>(true)) Set(state, "character", character);

            var cameraRig = new GameObject("Day2 Camera");
            var cameraGo = Child("Main Camera", cameraRig.transform, typeof(Camera), typeof(AudioListener), typeof(RoomCameraController));
            cameraGo.tag = "MainCamera";
            cameraGo.transform.localPosition = new Vector3(10f, 5.625f, -10f);
            var camera = cameraGo.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.625f;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.09f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            var controller = cameraGo.GetComponent<RoomCameraController>();
            controller.Configure(null, RoomCameraController.HorizontalFrames("Street", null, new Rect(0f, 0f, 160f, 11.25f)));
            Folder(Prefabs + "Presentation");
            PrefabUtility.SaveAsPrefabAssetAndConnect(cameraRig, Prefabs + "Presentation/Room Camera.prefab", InteractionMode.AutomatedAction);
            controller.Configure(runner.transform, RoomCameraController.HorizontalFrames("Street", root.transform, new Rect(0f, 0f, 160f, 11.25f)));
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            var hud = BuildHud(scene, character, out var objective, out var banner);
            SharedWorldInstaller.AddStatusHud(scene);

            var progress = runner.AddComponent<LevelProgressController>();
            Set(progress, "start", start);
            Set(progress, "fallLimit", -3f);
            Set(progress, "objective", objective);
            Set(progress, "openingObjective", Objectives[0]);
            Set(progress, "completionBanner", banner);
            Set(progress, "levelCamera", controller);
            var onRespawn = (UnityEvent)typeof(LevelProgressController).GetField("onRespawn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(progress);
            foreach (var cart in root.GetComponentsInChildren<ShuttlePlatform2D>(true)) UnityEventTools.AddPersistentListener(onRespawn, cart.ResetShuttle);
            foreach (var electric in root.GetComponentsInChildren<Day2ElectricHazard>(true)) UnityEventTools.AddPersistentListener(onRespawn, electric.ResetObstacle);
            foreach (var beer in root.GetComponentsInChildren<Day3Bottle>(true)) UnityEventTools.AddPersistentListener(onRespawn, beer.ResetBottle);
            EditorUtility.SetDirty(progress);
            PrefabUtility.RecordPrefabInstancePropertyModifications(progress);
            EditorSceneManager.MarkSceneDirty(scene);
            LevelMusicInstaller.EnsureScene(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath))
            {
                int afterStageOne = scenes.FindIndex(s => s.path == "Assets/Scenes/StageOne.unity");
                scenes.Insert(afterStageOne < 0 ? scenes.Count : afterStageOne + 1, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            Selection.activeGameObject = root;
        }

        private static GameObject BuildHud(Scene scene, CharacterAbilityController character, out Text objective, out GameObject banner)
        {
            var hud = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/StageOne/Presentation/Stage HUD.prefab"), scene);
            var texts = hud.GetComponentsInChildren<Text>(true).ToDictionary(t => t.name);
            texts["Stage Title"].text = "02   夜歸街道";
            texts["Stage Clear"].text = "第二關完成";
            texts["Restart Hint"].text = "已抵達巷口   /   R  再玩一次";
            texts["Controls"].text = "A / D 移動　空白鍵 二段跳　E 喝酒／K 清醒　J 醉影　R 重來　G 飛行";
            texts["Controls"].fontSize = 23;
            texts["Controls"].rectTransform.sizeDelta = new Vector2(1370f, 50f);
            texts["Controls"].transform.parent.GetComponent<RectTransform>().sizeDelta = new Vector2(1420f, 60f);
            objective = texts["Objective"];
            objective.text = Objectives[0];
            objective.fontSize = 27;
            objective.rectTransform.sizeDelta = new Vector2(850f, 70f);
            objective.transform.parent.GetComponent<RectTransform>().sizeDelta = new Vector2(900f, 190f);
            var hint = Child("World Hint", hud.transform, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            hint.sprite = SpriteAt(Art + "UI/ThoughtBubble.png");
            hint.type = Image.Type.Simple;
            hint.preserveAspect = true;
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = Vector2.one;
            hint.rectTransform.pivot = Vector2.one;
            hint.rectTransform.anchoredPosition = new Vector2(-32f, -26f);
            hint.rectTransform.sizeDelta = new Vector2(360f, 145f);
            var hintText = Child("Hint Text", hint.transform, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            hintText.font = objective.font;
            hintText.fontSize = 25;
            hintText.color = new Color(0.13f, 0.11f, 0.2f);
            hintText.alignment = TextAnchor.MiddleCenter;
            hintText.text = "E 喝酒　K 清醒\n地形 0.8 秒後改變";
            hintText.rectTransform.anchorMin = Vector2.zero;
            hintText.rectTransform.anchorMax = Vector2.one;
            hintText.rectTransform.offsetMin = new Vector2(25f, 35f);
            hintText.rectTransform.offsetMax = new Vector2(-25f, -15f);
            banner = texts["Stage Clear"].transform.parent.gameObject;
            banner.SetActive(false);
            PrefabUtility.SaveAsPrefabAssetAndConnect(hud, Prefabs + "Presentation/Street HUD.prefab", InteractionMode.AutomatedAction);
            return hud;
        }
    }
}
