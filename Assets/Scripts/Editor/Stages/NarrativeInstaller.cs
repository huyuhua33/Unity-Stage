using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.Timeline;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OverMyDeadBody.Editor
{
    public static class NarrativeInstaller
    {
        public const string FontSource = "Assets/Import/字體/內海字體/NaikaiFont-SemiBold.ttf";
        public const string PrefabPath = "Assets/Prefabs/Presentation/Narrative System.prefab";
        public const string DemoPath = "Assets/Scenes/DialogueDemo.unity";
        public const string ArrivalPath = "Assets/Settings/Narrative/StreetArrival.asset";
        public const string InspectPath = "Assets/Settings/Narrative/StreetInspect.asset";
        public const string FontPath = "Assets/Fonts/Naikai/Naikai SemiBold SDF.asset";

        [MenuItem("Over My Dead Body/Narrative/Play Dialogue Demo")]
        public static void PlayDemo()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoPath);
            if (scene == null) throw new InvalidOperationException("Create the narrative demo first.");
            // Like StagePlayMode.Play, override only this launch; its existing stop hook restores the default.
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Over My Dead Body/Narrative/Create System and Demo")]
        public static string Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Install narrative assets in Edit Mode.");
            if (TMP_Settings.instance == null)
            {
                TMP_PackageResourceImporter.ImportResources(true, false, false);
                return "TMP essentials are importing. Run Install again after import completes.";
            }
            Folder("Assets/Art/Dialogue");
            Folder("Assets/Settings/Narrative");
            Folder("Assets/Animation/Narrative");
            Folder("Assets/Prefabs/Presentation");
            TMP_FontAsset font = EnsureFont();
            Sprite frame = EnsureFrame();
            EnsureSequence(ArrivalPath, new[]
            {
                Line("street.arrival.001", "主角", "終於下班了……"),
                new NarrativeSequence.Step { kind = NarrativeSequence.StepKind.Cue, cue = "street.light", waitForCompletion = true },
                Line("street.arrival.002", "主角", "咦……路燈又閃了一下。"),
                Line("street.arrival.003", "主角", "沿著這條路，快點回家吧。")
            });
            EnsureSequence(InspectPath, new[]
            {
                Line("street.inspect.001", "主角", "這盞路燈，好像有點不對勁。"),
                new NarrativeSequence.Step { kind = NarrativeSequence.StepKind.Delay, seconds = 0.35f },
                Line("street.inspect.002", "主角", "還是別逗留太久了。")
            });
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = BuildSystem(preview, font, frame);
                    PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                }
                finally { EditorSceneManager.ClosePreviewScene(preview); }
            }
            if (!File.Exists(DemoPath)) BuildDemo(font);
            UpdateOpeningTypography();
            AssetDatabase.SaveAssets();
            return DemoPath;
        }

        private static NarrativeSequence.Step Line(string id, string name, string text) =>
            new() { kind = NarrativeSequence.StepKind.Dialogue, lineId = id, speaker = name, text = text };

        private static void EnsureSequence(string path, NarrativeSequence.Step[] steps)
        {
            if (AssetDatabase.LoadAssetAtPath<NarrativeSequence>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<NarrativeSequence>();
            AssetDatabase.CreateAsset(asset, path);
            var serialized = new SerializedObject(asset);
            var array = serialized.FindProperty("steps");
            array.arraySize = steps.Length;
            for (int i = 0; i < steps.Length; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                var step = steps[i];
                element.FindPropertyRelative("kind").enumValueIndex = (int)step.kind;
                element.FindPropertyRelative("lineId").stringValue = step.lineId;
                element.FindPropertyRelative("speaker").stringValue = step.speaker;
                element.FindPropertyRelative("text").stringValue = step.text;
                element.FindPropertyRelative("cue").stringValue = step.cue;
                element.FindPropertyRelative("seconds").floatValue = step.seconds;
                element.FindPropertyRelative("waitForCompletion").boolValue = step.waitForCompletion;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TMP_FontAsset EnsureFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font != null) return font;
            font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(FontSource),
                80, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            font.name = "Naikai SemiBold SDF";
            AssetDatabase.CreateAsset(font, FontPath);
            AssetDatabase.AddObjectToAsset(font.material, font);
            foreach (Texture2D atlas in font.atlasTextures)
            {
                atlas.name = "Naikai SemiBold Atlas";
                AssetDatabase.AddObjectToAsset(atlas, font);
            }
            font.TryAddCharacters("主角終於下班了……咦路燈又閃一下沿著這條快點回家吧盞好像有不對勁還是別逗留太久操作移動跳躍繼續關閉走到右側按調查／，。！？： FADSpaceEnterEsc0123456789");
            EditorUtility.SetDirty(font);
            return font;
        }

        private static Sprite EnsureFrame()
        {
            const string path = "Assets/Art/Dialogue/DialogueFrame.asset";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Import/Intro 用圖片/Dialog.png");
            // Only the painted frame; the source PNG also contains stray pixels above it.
            float scale = texture.width / 1920f;
            sprite = Sprite.Create(texture, new Rect(38f * scale, 40f * scale, 1846f * scale, 202f * scale),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(90, 60, 90, 60) * scale);
            sprite.name = "Dialogue Frame (Import crop)";
            AssetDatabase.CreateAsset(sprite, path);
            return sprite;
        }

        private static GameObject BuildSystem(Scene scene, TMP_FontAsset font, Sprite frame)
        {
            GameObject root = Create("Narrative System", scene);
            var player = root.AddComponent<NarrativePlayer>();
            root.AddComponent<NarrativeInput>();
            var bridge = root.AddComponent<NarrativeAnimationBridge>();
            Set(bridge, "player", player);
            var canvasObject = Create("Dialogue Canvas", scene, root.transform, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var safe = Create("Safe Area", scene, canvasObject.transform, typeof(RectTransform));
            Stretch(safe.GetComponent<RectTransform>(), Vector2.zero, Vector2.zero);
            var panel = Create("Dialogue Panel", scene, safe.transform, typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(38f, 40f);
            rect.offsetMax = new Vector2(-36f, 242f);
            var image = panel.GetComponent<Image>();
            image.sprite = frame;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            var group = panel.GetComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            var name = Label("Speaker", panel.transform, font, 32, "主角");
            Stretch(name.rectTransform, new Vector2(90, 154), new Vector2(-90, -8));
            var body = Label("Dialogue", panel.transform, font, 64, "終於下班了……");
            Stretch(body.rectTransform, new Vector2(90, 46), new Vector2(-120, -46));
            body.alignment = TextAlignmentOptions.MidlineLeft;
            body.overflowMode = TextOverflowModes.Page;
            body.textWrappingMode = TextWrappingModes.Normal;
            var indicator = Create("Continue Arrow", scene, panel.transform, typeof(RectTransform), typeof(Image));
            var arrow = indicator.GetComponent<Image>();
            arrow.sprite = LoadWholeSprite("Assets/Import/Intro 用圖片/Arrow.png");
            arrow.preserveAspect = true;
            arrow.raycastTarget = false;
            var arrowRect = arrow.rectTransform;
            arrowRect.anchorMin = arrowRect.anchorMax = arrowRect.pivot = new Vector2(1f, 0f);
            arrowRect.anchoredPosition = new Vector2(-40, 32);
            arrowRect.sizeDelta = new Vector2(46, 46);
            var view = panel.AddComponent<DialogueView>();
            Set(view, "group", group);
            Set(view, "body", body);
            Set(view, "speaker", name);
            Set(view, "continueIndicator", indicator);
            Set(player, "view", view);
            return root;
        }

        private static void BuildDemo(TMP_FontAsset font)
        {
            Scene original = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var camera = Create("Demo Camera", scene, null, typeof(Camera)).GetComponent<Camera>();
                camera.tag = "MainCamera";
                camera.orthographic = true;
                camera.orthographicSize = 5.4f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.025f, 0.035f, 0.12f);
                camera.transform.position = new Vector3(0, 0, -10);
                var background = Create("Street Art from Import", scene, null, typeof(SpriteRenderer), typeof(Animator));
                var renderer = background.GetComponent<SpriteRenderer>();
                renderer.sprite = LoadWholeSprite("Assets/Import/Intro 用圖片/Scene 05.png");
                renderer.sortingOrder = -100;
                float scale = 19.2f / renderer.sprite.bounds.size.x;
                background.transform.localScale = new Vector3(scale, scale, 1);
                background.transform.position = new Vector3(0, 0, 5);
                var runner = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab"), scene);
                runner.name = "Runner";
                runner.transform.position = new Vector3(-5, -2.15f, 0);
                var floor = Create("Walkable Ground", scene, null, typeof(BoxCollider2D));
                floor.transform.position = new Vector3(0, -2.8f, 0);
                floor.GetComponent<BoxCollider2D>().size = new Vector2(22f, 1f);
                foreach (float x in new[] { -9.3f, 9.3f })
                {
                    var wall = Create("Boundary", scene, null, typeof(BoxCollider2D));
                    wall.transform.position = new Vector3(x, 0, 0);
                    wall.GetComponent<BoxCollider2D>().size = new Vector2(0.3f, 12f);
                }
                var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                var player = root.GetComponent<NarrativePlayer>();
                var timeline = EnsureTimeline();
                var director = root.AddComponent<PlayableDirector>();
                director.playOnAwake = false;
                director.playableAsset = timeline;
                director.extrapolationMode = DirectorWrapMode.None;
                foreach (var output in timeline.outputs) director.SetGenericBinding(output.sourceObject, background.GetComponent<Animator>());
                var bridge = root.GetComponent<NarrativeAnimationBridge>();
                var serialized = new SerializedObject(bridge);
                var bindings = serialized.FindProperty("bindings");
                bindings.arraySize = 1;
                bindings.GetArrayElementAtIndex(0).FindPropertyRelative("cue").stringValue = "street.light";
                bindings.GetArrayElementAtIndex(0).FindPropertyRelative("timeline").objectReferenceValue = director;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                CreateTrigger(scene, "Arrival Trigger", new Vector2(-5, -1), player, ArrivalPath, false, true);
                var inspection = CreateTrigger(scene, "Inspect Trigger (F)", new Vector2(3, -1), player, InspectPath, true, false);
                var canvas = root.GetComponentInChildren<Canvas>();
                var controls = Label("Controls", canvas.transform, font, 26, "A／D 移動　Space 跳躍　Enter／點擊 繼續　Esc 關閉");
                controls.alignment = TextAlignmentOptions.Center;
                controls.rectTransform.anchorMin = new Vector2(0, 1);
                controls.rectTransform.anchorMax = new Vector2(1, 1);
                controls.rectTransform.pivot = new Vector2(0.5f, 1);
                controls.rectTransform.offsetMin = new Vector2(30, -70);
                controls.rectTransform.offsetMax = new Vector2(-30, -20);
                var prompt = Label("Interaction Prompt", canvas.transform, font, 36, "F　調查路燈");
                prompt.alignment = TextAlignmentOptions.Center;
                prompt.rectTransform.anchorMin = prompt.rectTransform.anchorMax = new Vector2(0.66f, 0.57f);
                prompt.rectTransform.sizeDelta = new Vector2(400, 80);
                Set(inspection, "interactionPrompt", prompt.gameObject);
                Create("EventSystem", scene, null, typeof(EventSystem), typeof(InputSystemUIInputModule));
                EditorSceneManager.SaveScene(scene, DemoPath);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            }
        }

        private static TimelineAsset EnsureTimeline()
        {
            const string path = "Assets/Animation/Narrative/StreetLight.playable";
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
            if (timeline != null) return timeline;
            var clip = new AnimationClip { name = "Street Light Flicker", frameRate = 30 };
            foreach (string channel in new[] { "r", "g", "b" })
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color." + channel),
                    new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.15f, 0.35f), new Keyframe(0.25f, 1),
                        new Keyframe(0.4f, 0.55f), new Keyframe(0.55f, 1), new Keyframe(0.8f, 1)));
            AssetDatabase.CreateAsset(clip, "Assets/Animation/Narrative/StreetLight.anim");
            timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, path);
            var track = timeline.CreateTrack<AnimationTrack>(null, "Street Light");
            var timelineClip = track.CreateClip(clip);
            timelineClip.duration = 0.8;
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = 0.8;
            EditorUtility.SetDirty(timeline);
            return timeline;
        }

        private static NarrativeTrigger CreateTrigger(Scene scene, string name, Vector2 position,
            NarrativePlayer player, string sequence, bool interact, bool once)
        {
            var root = Create(name, scene, null, typeof(BoxCollider2D), typeof(NarrativeTrigger));
            root.transform.position = position;
            var collider = root.GetComponent<BoxCollider2D>();
            collider.isTrigger = true;
            collider.size = new Vector2(3f, 4f);
            var trigger = root.GetComponent<NarrativeTrigger>();
            Set(trigger, "player", player);
            Set(trigger, "sequence", AssetDatabase.LoadAssetAtPath<NarrativeSequence>(sequence));
            var serialized = new SerializedObject(trigger);
            serialized.FindProperty("activation").enumValueIndex = interact ? 1 : 0;
            serialized.FindProperty("once").boolValue = once;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return trigger;
        }

        public static void UpdateOpeningTypography()
        {
            const string path = "Assets/Prefabs/OMDB_InteractiveIntro.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ApplyOpeningFont(root.GetComponent<IntroStage>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            foreach (string scenePath in new[] { "Assets/Scenes/Opening.unity", "Assets/Scenes/IntroDemo.unity" })
            {
                Scene scene = SceneManager.GetSceneByPath(scenePath);
                bool wasOpen = scene.IsValid() && scene.isLoaded;
                if (wasOpen && scene.isDirty) continue;
                if (!wasOpen) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                foreach (var stage in scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<IntroStage>(true)))
                    ApplyOpeningFont(stage);
                EditorSceneManager.SaveScene(scene);
                if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void ApplyOpeningFont(IntroStage stage)
        {
            if (stage == null || stage.DialoguePlayer == null) return;
            var text = stage.DialoguePlayer.View.Body;
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            text.fontStyle = FontStyles.Normal;
            text.fontSize = 64;
            text.color = Color.white;
            text.enableAutoSizing = false;
            EditorUtility.SetDirty(text);
            if (PrefabUtility.IsPartOfPrefabInstance(text)) PrefabUtility.RecordPrefabInstancePropertyModifications(text);
        }

        private static Sprite LoadWholeSprite(string source)
        {
            string path = "Assets/Art/Dialogue/" + Path.GetFileName(source);
            if (!File.Exists(path)) AssetDatabase.CopyAsset(source, path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, float size, string value)
        {
            var root = Create(name, parent.gameObject.scene, parent, typeof(RectTransform), typeof(TextMeshProUGUI));
            var text = root.GetComponent<TMP_Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyles.Normal;
            text.color = Color.white;
            text.enableAutoSizing = false;
            text.richText = false;
            text.raycastTarget = false;
            text.text = value;
            text.alignment = TextAlignmentOptions.TopLeft;
            return text;
        }
        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = min;
            rect.offsetMax = max;
        }
        private static GameObject Create(string name, Scene scene, Transform parent = null, params Type[] components)
        {
            var root = new GameObject(name, components);
            SceneManager.MoveGameObjectToScene(root, scene);
            if (parent != null) root.transform.SetParent(parent, false);
            return root;
        }
        private static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Folder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
