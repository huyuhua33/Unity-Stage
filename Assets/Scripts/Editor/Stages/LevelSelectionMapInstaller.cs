using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UI = UnityEngine.UI;

namespace OverMyDeadBody.Editor
{
    public static class LevelSelectionMapInstaller
    {
        private const string ImportFolder = "Assets/Import/關卡地圖";
        internal const string PrefabPath = "Assets/Prefabs/Presentation/Level Selection Map.prefab";
        private const string FontPath = "Assets/Fonts/Naikai/Naikai SemiBold SDF.asset";
        private static readonly Vector2 DesignSize = new Vector2(1920, 1080);
        private static readonly Color Ink = new Color32(14, 21, 46, 241);
        private static readonly Color Paper = new Color32(255, 242, 219, 255);
        private static readonly Color Gold = new Color32(255, 203, 114, 255);
        private static readonly Color Muted = new Color32(182, 199, 232, 255);

        private readonly struct Location
        {
            public readonly string Art, Name, Caption, Scene;
            public readonly Vector2 Marker;
            public readonly Rect HitArea;

            public Location(string art, string name, string caption, GameStage? stage, Vector2 marker, Rect hitArea)
            {
                Art = art;
                Name = name;
                Caption = caption;
                Scene = stage.HasValue ? GameStages.Path(stage.Value) : string.Empty;
                Marker = marker;
                HitArea = hitArea;
            }
        }

        // Marker and click areas sit over each building. Artwork placement comes from Placement.csv.
        private static readonly Location[] Locations =
        {
            new Location("01_Office", "夜間辦公室", "第一天", GameStage.Day1, new Vector2(169, 610), new Rect(43, 650, 284, 337)),
            new Location("02_Street", "夜歸街道", "第二天", GameStage.Day2, new Vector2(499, 492), new Rect(337, 533, 365, 218)),
            new Location("03_Warehouse", "倉庫", "第三天", GameStage.Day3, new Vector2(793, 322), new Rect(706, 364, 283, 254)),
            new Location("04_Factory_Bridge", "工廠", "第四天", GameStage.Day4, new Vector2(1140, 208), new Rect(998, 251, 338, 349)),
            new Location("05_Metro", "捷運站", "第五天", GameStage.Day5, new Vector2(1515, 407), new Rect(1368, 449, 301, 225))
        };

        // Each section ends at its destination's entrance. The next section continues from that point.
        private static readonly (GameStage stage, Vector2[] points)[] RoadSections =
        {
            (GameStage.Intro, new Vector2[] { new(37, 1058) }),
            (GameStage.Day1, new Vector2[] { new(73, 1039), new(115, 1023), new(162, 1008), new(218, 998) }),
            (GameStage.Day2, new Vector2[]
            {
                new(270, 995), new(321, 995), new(369, 990), new(408, 981), new(431, 964),
                new(440, 940), new(440, 914), new(433, 891), new(425, 866), new(424, 846),
                new(432, 828), new(452, 811), new(476, 802), new(507, 789), new(540, 773),
                new(570, 757), new(597, 748), new(631, 743)
            }),
            (GameStage.Day3, new Vector2[]
            {
                new(666, 739), new(696, 736), new(723, 724), new(745, 704), new(760, 679),
                new(774, 659), new(793, 640), new(823, 629), new(858, 624), new(893, 624)
            }),
            (GameStage.Day4, new Vector2[]
            {
                new(925, 628), new(960, 632), new(997, 633), new(1030, 629), new(1056, 621),
                new(1084, 612), new(1110, 606), new(1142, 604), new(1174, 604), new(1201, 605)
            }),
            // Along the road past the factory, then up the metro stairs into the station.
            (GameStage.Day5, new Vector2[]
            {
                new(1228, 610), new(1256, 618), new(1284, 628), new(1312, 640), new(1340, 650),
                new(1368, 657), new(1396, 661), new(1425, 663), new(1455, 661), new(1482, 655),
                new(1488, 632), new(1492, 608), new(1495, 592)
            })
        };

        [MenuItem("Over My Dead Body/Stages/Install Level Selection Map", false, 42)]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before installing the level map.");

            string path = GameStages.Path(GameStage.Intro);
            Scene original = SceneManager.GetActiveScene();
            Scene opening = SceneManager.GetSceneByPath(path);
            bool opened = !opening.isLoaded;
            if (!opened && opening.isDirty)
                throw new InvalidOperationException("Save Opening before installing the level map.");
            if (opened) opening = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            try
            {
                IntroStage intro = Find<IntroStage>(opening);
                SimpleGameMenu pause = Find<SimpleGameMenu>(opening);
                if (intro == null || pause == null)
                    throw new InvalidOperationException("Opening needs its intro and shared pause menu.");

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) ?? CreatePrefab();
                if (prefab.GetComponent<LevelMapTravel>() == null) InstallTravel();
                else SyncPrefab();

                LevelSelectionMap map = Find<LevelSelectionMap>(opening);
                if (map == null)
                {
                    prefab = RequireAsset<GameObject>(PrefabPath);
                    map = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, opening)).GetComponent<LevelSelectionMap>();
                }

                var mapData = new SerializedObject(map);
                mapData.FindProperty("pauseMenu").objectReferenceValue = pause;
                mapData.ApplyModifiedPropertiesWithoutUndo();
                var introData = new SerializedObject(intro);
                introData.FindProperty("levelSelectionMap").objectReferenceValue = map;
                introData.ApplyModifiedPropertiesWithoutUndo();

                if (!EditorSceneManager.SaveScene(opening)) throw new IOException("Could not save " + path);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(opening, true);
                if (original.isLoaded) SceneManager.SetActiveScene(original);
            }
        }

        private static void InstallTravel()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var map = root.GetComponent<LevelSelectionMap>();
                var frame = root.transform.Find("Map Panel/Map Frame");
                var runnerRect = Child("Runner", frame);
                runnerRect.anchorMin = runnerRect.anchorMax = Vector2.up;
                // The 512 px protagonist frames share a baseline 25 px from the bottom.
                runnerRect.pivot = new Vector2(0.5f, 25f / 512f);
                runnerRect.sizeDelta = new Vector2(88f, 88f);
                var runner = AddImage(runnerRect, Color.white);
                runner.preserveAspect = true;
                runnerRect.gameObject.SetActive(false);

                var runKeys = SpriteKeys("Assets/Animation/RunnerRun.anim");
                int count = runKeys.Length;
                if (runKeys[count - 1].value == runKeys[count - 2].value) count--;
                var travel = root.AddComponent<LevelMapTravel>();
                var travelData = new SerializedObject(travel);
                travelData.FindProperty("runner").objectReferenceValue = runner;
                travelData.FindProperty("arrivalFrame").objectReferenceValue = SpriteKeys("Assets/Animation/RunnerIdle.anim")[0].value;
                travelData.FindProperty("secondsPerFrame").floatValue = runKeys[1].time - runKeys[0].time;
                var runFrames = travelData.FindProperty("runFrames");
                runFrames.arraySize = count;
                for (int i = 0; i < count; i++)
                    runFrames.GetArrayElementAtIndex(i).objectReferenceValue = runKeys[i].value;

                WriteRoad(travelData);
                travelData.ApplyModifiedPropertiesWithoutUndo();

                var mapData = new SerializedObject(map);
                mapData.FindProperty("travel").objectReferenceValue = travel;
                mapData.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved) throw new IOException("Could not save " + PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Brings an existing prefab in line with Locations and RoadSections (open/closed places, captions, road, stops)
        // without rebuilding it, so later hand tuning of the prefab survives.
        [MenuItem("Over My Dead Body/Stages/Sync Level Selection Map", false, 43)]
        public static void SyncPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var entries = root.GetComponentsInChildren<LevelMapLocation>(true);
                var buttons = new List<UI.Button>();
                foreach (var location in Locations)
                {
                    var entry = entries.Single(item => item.name == location.Name);
                    bool open = !string.IsNullOrEmpty(location.Scene);
                    var data = new SerializedObject(entry);
                    data.FindProperty("scenePath").stringValue = location.Scene;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    var button = entry.GetComponent<UI.Button>();
                    button.interactable = open;
                    Color badge = open ? Gold : Muted;
                    entry.transform.Find("Accent").GetComponent<UI.Image>().color = badge;
                    var status = entry.transform.Find("Status").GetComponent<TMP_Text>();
                    status.text = location.Caption;
                    status.color = badge;
                    if (open) buttons.Add(button);
                }

                var back = root.GetComponentsInChildren<UI.Button>(true).Single(item => item.name == "Back");
                for (int index = 0; index < buttons.Count; index++)
                    SetNavigation(buttons[index], buttons[(index + buttons.Count - 1) % buttons.Count],
                        buttons[(index + 1) % buttons.Count], back, null);
                SetNavigation(back, null, null, null, buttons[0]);

                var travelData = new SerializedObject(root.GetComponent<LevelMapTravel>());
                WriteRoad(travelData);
                travelData.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved) throw new IOException("Could not save " + PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        internal static void WriteRoad(SerializedObject travelData)
        {
            var road = travelData.FindProperty("road");
            road.arraySize = RoadSections.Sum(section => section.points.Length);
            var stops = travelData.FindProperty("stops");
            stops.arraySize = RoadSections.Length;
            int waypoint = 0;
            for (int i = 0; i < RoadSections.Length; i++)
            {
                var section = RoadSections[i];
                foreach (var point in section.points)
                    road.GetArrayElementAtIndex(waypoint++).vector2Value = point;
                var stop = stops.GetArrayElementAtIndex(i);
                stop.FindPropertyRelative("stage").intValue = (int)section.stage;
                stop.FindPropertyRelative("waypoint").intValue = waypoint - 1;
            }
        }

        private static ObjectReferenceKeyframe[] SpriteKeys(string path)
        {
            var clip = RequireAsset<AnimationClip>(path);
            var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip)
                .Single(item => item.type == typeof(SpriteRenderer) && item.propertyName == "m_Sprite");
            return AnimationUtility.GetObjectReferenceCurve(clip, binding);
        }

        private static GameObject CreatePrefab()
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("Level Selection Map", typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(root, preview);
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 400;
                var scaler = root.AddComponent<UI.CanvasScaler>();
                scaler.uiScaleMode = UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.screenMatchMode = UI.CanvasScaler.ScreenMatchMode.Expand;
                scaler.referenceResolution = DesignSize;
                root.AddComponent<UI.GraphicRaycaster>();
                var map = root.AddComponent<LevelSelectionMap>();
                var font = RequireAsset<TMP_FontAsset>(FontPath);

                var launch = CreateButton("Open Level Map", root.transform);
                var launchRect = (RectTransform)launch.transform;
                launchRect.anchorMin = launchRect.anchorMax = launchRect.pivot = Vector2.zero;
                launchRect.anchoredPosition = new Vector2(48, 49);
                launchRect.sizeDelta = new Vector2(385, 76);
                var launchNavigation = launch.navigation;
                launchNavigation.mode = UI.Navigation.Mode.None;
                launch.navigation = launchNavigation;
                Text("Level Map", launchRect, font, "選擇關卡", 30, Paper, new Rect(20, 0, 145, 76));
                Text("Shortcut", launchRect, font, "[M]", 27, Gold, new Rect(168, 0, 209, 76));
                UnityEventTools.AddPersistentListener(launch.onClick, map.Open);

                var panel = Child("Map Panel", root.transform);
                Stretch(panel);
                panel.gameObject.AddComponent<UI.Image>().color = new Color32(7, 12, 27, 255);
                var frame = Child("Map Frame", panel);
                frame.sizeDelta = DesignSize;
                var aspect = frame.gameObject.AddComponent<UI.AspectRatioFitter>();
                aspect.aspectRatio = DesignSize.x / DesignSize.y;
                aspect.aspectMode = UI.AspectRatioFitter.AspectMode.FitInParent;

                MakeArtwork("Background", frame, RequireAsset<Texture2D>(ImportFolder + "/00_Background_1920x1080.png"),
                    new Rect(Vector2.zero, DesignSize));
                var art = new Dictionary<string, UI.RawImage>();
                foreach (var entry in File.ReadLines(ImportFolder + "/Placement.csv").Skip(1)
                    .Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Split(','))
                    .OrderBy(row => Number(row[7])))
                {
                    var bounds = new Rect(Number(entry[1]), Number(entry[2]), Number(entry[3]), Number(entry[4]));
                    var texture = LoadArt(entry[0], "Off");
                    if (texture.width != bounds.width || texture.height != bounds.height)
                        throw new InvalidOperationException("Texture size differs from Placement.csv: " + entry[0]);
                    art.Add(entry[0], MakeArtwork(entry[0], frame, texture, bounds));
                }

                var controls = Child("Selection Controls", frame);
                Stretch(controls);
                var heading = Child("Heading", controls);
                Place(heading, new Rect(48, 48, 410, 137));
                AddImage(heading, Ink);
                Text("Title", heading, font, "選擇關卡", 61, Paper, new Rect(26, 12, 358, 71));
                Text("Instruction", heading, font, "選擇要前往的地點", 27, Muted, new Rect(29, 82, 352, 43));

                var back = CreateButton("Back", controls);
                Place((RectTransform)back.transform, new Rect(1697, 48, 175, 63));
                Text("Label", back.transform, font, "返回", 29, Paper, new Rect(25, 0, 126, 63));
                UnityEventTools.AddPersistentListener(back.onClick, map.Close);

                var buttons = new List<UI.Button>();
                foreach (var location in Locations)
                {
                    var locationButton = CreateLocation(location, controls, map, art[location.Art], font);
                    locationButton.interactable = !string.IsNullOrEmpty(location.Scene);
                    if (locationButton.interactable) buttons.Add(locationButton);
                }

                for (int index = 0; index < buttons.Count; index++)
                {
                    int previous = (index + buttons.Count - 1) % buttons.Count;
                    int next = (index + 1) % buttons.Count;
                    SetNavigation(buttons[index], buttons[previous], buttons[next], back, null);
                }
                SetNavigation(back, null, null, null, buttons[0]);

                var data = new SerializedObject(map);
                data.FindProperty("panel").objectReferenceValue = panel.gameObject;
                data.FindProperty("launchButton").objectReferenceValue = launchRect;
                data.FindProperty("firstLocation").objectReferenceValue = buttons[0].GetComponent<LevelMapLocation>();
                data.FindProperty("selectionControls").objectReferenceValue = controls.gameObject;
                data.ApplyModifiedPropertiesWithoutUndo();
                launch.gameObject.SetActive(false);
                panel.gameObject.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath)
                    ?? throw new IOException("Could not save " + PrefabPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static UI.Button CreateLocation(Location location, Transform frame, LevelSelectionMap map,
            UI.RawImage artwork, TMP_FontAsset font)
        {
            var button = CreateButton(location.Name, frame);
            var card = (RectTransform)button.transform;
            var cardBounds = new Rect(location.Marker - new Vector2(111, 36), new Vector2(222, 72));
            Place(card, cardBounds);
            var hotspot = Child("Building Hit Area", card);
            Place(hotspot, new Rect(location.HitArea.position - cardBounds.position, location.HitArea.size));
            AddImage(hotspot, Color.clear).raycastTarget = true;

            var accent = Child("Accent", card);
            Place(accent, new Rect(0, 0, 3, 72));
            Color badge = string.IsNullOrEmpty(location.Scene) ? Muted : Gold;
            AddImage(accent, badge);
            var caption = Text("Status", card, font, location.Caption, 19, badge, new Rect(15, 5, 195, 23));
            caption.characterSpacing = 5;
            Text("Name", card, font, location.Name, 32, Paper, new Rect(15, 26, 195, 39));

            var entry = card.gameObject.AddComponent<LevelMapLocation>();
            var lit = LoadArt(location.Art, "On");
            if (lit.width != artwork.texture.width || lit.height != artwork.texture.height)
                throw new InvalidOperationException("Light variants have different sizes: " + location.Art);
            var data = new SerializedObject(entry);
            data.FindProperty("map").objectReferenceValue = map;
            data.FindProperty("artwork").objectReferenceValue = artwork;
            data.FindProperty("unlit").objectReferenceValue = artwork.texture;
            data.FindProperty("lit").objectReferenceValue = lit;
            data.FindProperty("scenePath").stringValue = location.Scene;
            data.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener(button.onClick, entry.Enter);
            return button;
        }

        private static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).SingleOrDefault();

        private static float Number(string value) => float.Parse(value, CultureInfo.InvariantCulture);

        private static Texture2D LoadArt(string name, string state) =>
            RequireAsset<Texture2D>($"{ImportFolder}/Sprites/{name}_{state}.png");

        private static T RequireAsset<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

        private static RectTransform Child(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        private static void Place(RectTransform rect, Rect bounds)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
            rect.sizeDelta = bounds.size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static UI.RawImage MakeArtwork(string name, Transform parent, Texture2D texture, Rect bounds)
        {
            var rect = Child(name, parent);
            Place(rect, bounds);
            var image = rect.gameObject.AddComponent<UI.RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private static UI.Image AddImage(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static UI.Button CreateButton(string name, Transform parent)
        {
            var rect = Child(name, parent);
            var image = AddImage(rect, Color.white);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UI.Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Ink;
            colors.highlightedColor = colors.selectedColor = new Color32(42, 53, 100, 255);
            colors.pressedColor = new Color32(52, 65, 122, 255);
            button.colors = colors;
            return button;
        }

        private static void SetNavigation(UI.Button button, UI.Button left, UI.Button right, UI.Button up, UI.Button down)
        {
            button.navigation = new UI.Navigation
            {
                mode = UI.Navigation.Mode.Explicit,
                selectOnLeft = left,
                selectOnRight = right,
                selectOnUp = up,
                selectOnDown = down
            };
        }

        private static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, string content,
            float size, Color color, Rect bounds)
        {
            var rect = Child(name, parent);
            Place(rect, bounds);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.text = content;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }
    }
}
