using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OverMyDeadBody.Editor
{
    public static class StoryNarrativeInstaller
    {
        public const string SourcePath = "Assets/Settings/Narrative/Story/story-script.json";
        private const string OutsideRoomPath = "Assets/Prefabs/Day3/ReferenceRooms/Room L3-0.prefab";
        private const string StoryBottleName = "Anchor Bottle (15,16)";
        public static string SequencePath(string id) => "Assets/Settings/Narrative/Story/" + id + ".asset";

        [MenuItem("Over My Dead Body/Narrative/Sync Story JSON")]
        public static string SyncDialogueData()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play Mode before syncing story dialogue.");

            var source = ReadSource();
            int count = 0;
            foreach (var item in source["sequences"].OfType<JObject>())
            {
                var sequence = WriteSequence(item);
                AssetDatabase.SaveAssetIfDirty(sequence);
                count++;
            }
            return "Synced " + count + " story dialogue sequences from JSON.";
        }

        [MenuItem("Over My Dead Body/Narrative/Install Document Story")]
        public static string Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            var source = ReadSource();
            foreach (var item in source["sequences"].OfType<JObject>()) WriteSequence(item);
            var original = SceneManager.GetActiveScene();
            foreach (string stage in new[] { "Day1", "Day2" })
            {
                string path = "Assets/Scenes/" + stage + ".unity";
                var scene = SceneManager.GetSceneByPath(path);
                bool alreadyOpen = scene.IsValid() && scene.isLoaded;
                if (alreadyOpen && scene.isDirty) throw new InvalidOperationException("Save scene changes before installing: " + path);
                Backup(path);
                if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try { InstallStage(scene, stage, source); PlaytestFeedbackUpdate.ApplyStage(scene); EditorSceneManager.SaveScene(scene); }
                finally { if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true); }
            }
            InstallDay3Scene(source);
            InstallOpening();
            if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NarrativeInstaller.FontPath);
            font.TryAddCharacters(string.Concat(source["sequences"].SelectMany(s => s["steps"])
                .Select(s => (string)s["speaker"] + (string)s["text"])) + "主角醉漢阿彌陀佛姐：！");
            AssetDatabase.SaveAssetIfDirty(font);
            AssetDatabase.SaveAssets();
            return "Installed Intro and Day1–Day3 dialogue and gameplay conditions.";
        }

        [MenuItem("Over My Dead Body/Narrative/Install Day3 Story")]
        public static void InstallDay3Story()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            var source = ReadSource();
            InstallDay3Scene(source);
        }

        private static void InstallDay3Scene(JObject source)
        {
            const string path = Day3ReferenceBuilder.ScenePath;
            var scene = SceneManager.GetSceneByPath(path);
            bool alreadyOpen = scene.isLoaded;
            if (alreadyOpen && scene.isDirty) throw new InvalidOperationException("Save scene changes before installing: " + path);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutsideRoomPath);
            if (prefab.transform.Find("Static/" + StoryBottleName) == null)
            {
                var room = PrefabUtility.LoadPrefabContents(OutsideRoomPath);
                try
                {
                    var bottle = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(
                        "Assets/Prefabs/Day3/Anchor Bottle.prefab"), room.transform.Find("Static"));
                    bottle.name = StoryBottleName;
                    bottle.transform.localPosition = new Vector3(15.5f * Day3Room.TileSize, Day3Room.TileSize, 0f);
                    PrefabUtility.SaveAsPrefabAsset(room, OutsideRoomPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(room); }
            }

            var original = SceneManager.GetActiveScene();
            if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                InstallDay3InScene(scene, source);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + path);
            }
            finally
            {
                if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true);
                if (original.isLoaded) SceneManager.SetActiveScene(original);
            }
        }

        internal static void InstallDay3InScene(Scene scene) => InstallDay3InScene(scene, ReadSource());

        private static void InstallDay3InScene(Scene scene, JObject source)
        {
            foreach (var item in source["sequences"].OfType<JObject>().Where(item => (string)item["stage"] == "Day3"))
                AssetDatabase.SaveAssetIfDirty(WriteSequence(item));
            InstallStage(scene, "Day3", source);
        }

        // Day5's story rooms: the dialogue assets and the scene's "Day5 Story" root (Day5StoryRooms places the triggers).
        internal static LevelNarrative InstallDay5InScene(Scene scene)
        {
            var source = ReadSource();
            foreach (var item in source["sequences"].OfType<JObject>().Where(item => (string)item["stage"] == "Day5"))
                AssetDatabase.SaveAssetIfDirty(WriteSequence(item));
            InstallStage(scene, "Day5", source);
            return scene.GetRootGameObjects().Single(r => r.name == "Day5 Story").GetComponent<LevelNarrative>();
        }

        private static JObject ReadSource()
        {
            var source = JObject.Parse(File.ReadAllText(SourcePath));
            ValidateSource(source);
            return source;
        }

        // Validate the entire document before changing any existing dialogue asset.
        internal static void ValidateSource(JObject source)
        {
            if (!(source["sequences"] is JArray sequences) || sequences.Count == 0)
                throw new InvalidDataException("Story JSON requires a non-empty sequences array.");

            var ids = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var token in sequences)
            {
                if (!(token is JObject item))
                    throw new InvalidDataException("Each story sequence must be an object.");
                string id = (string)item["id"];
                if (string.IsNullOrWhiteSpace(id) || id == "." || id == ".." ||
                    id.Any(c => !char.IsLetterOrDigit(c) && c != '.' && c != '-' && c != '_') || !ids.Add(id))
                    throw new InvalidDataException("Story sequence IDs must be unique asset names: " + id);
                if (!(item["steps"] is JArray steps) || steps.Count == 0)
                    throw new InvalidDataException("Story sequence has no steps: " + id);

                var parsed = steps.ToObject<NarrativeSequence.Step[]>();
                for (int i = 0; i < parsed.Length; i++)
                {
                    var step = parsed[i];
                    if (step == null || !Enum.IsDefined(typeof(NarrativeSequence.StepKind), step.kind) ||
                        (step.IsLine &&
                         string.IsNullOrWhiteSpace(step.text) && string.IsNullOrWhiteSpace(step.lineId)) ||
                        (step.kind == NarrativeSequence.StepKind.Cue && string.IsNullOrWhiteSpace(step.cue)) ||
                        (step.revealBeats?.Length > 0 && (!step.IsLine || step.seconds <= 0f ||
                            step.revealBeats.Any(beat => beat <= 0))) ||
                        float.IsNaN(step.seconds) || float.IsInfinity(step.seconds) || step.seconds < 0f)
                        throw new InvalidDataException("Invalid story step " + i + " in " + id);
                }
            }
        }

        private static NarrativeSequence WriteSequence(JObject item)
        {
            string path = SequencePath((string)item["id"]);
            var asset = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<NarrativeSequence>();
                AssetDatabase.CreateAsset(asset, path);
            }
            var steps = item["steps"].ToObject<NarrativeSequence.Step[]>();
            var serialized = new SerializedObject(asset);
            var array = serialized.FindProperty("steps");
            array.arraySize = steps.Length;
            for (int i = 0; i < steps.Length; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                var step = steps[i];
                element.FindPropertyRelative("kind").enumValueIndex = (int)step.kind;
                element.FindPropertyRelative("lineId").stringValue = step.lineId ?? "";
                element.FindPropertyRelative("speaker").stringValue = step.speaker ?? "";
                element.FindPropertyRelative("text").stringValue = step.text ?? "";
                element.FindPropertyRelative("seconds").floatValue = step.seconds;
                var beats = element.FindPropertyRelative("revealBeats");
                beats.arraySize = step.revealBeats?.Length ?? 0;
                for (int beat = 0; beat < beats.arraySize; beat++)
                    beats.GetArrayElementAtIndex(beat).intValue = step.revealBeats[beat];
                element.FindPropertyRelative("cue").stringValue = step.cue ?? "";
                element.FindPropertyRelative("waitForCompletion").boolValue = step.waitForCompletion;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }

        private static T[] Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        private static void InstallStage(Scene scene, string stage, JObject source)
        {
            var actor = Find<PlatformerMotor>(scene).Single();
            var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == stage + " Story");
            if (root == null)
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(NarrativeInstaller.PrefabPath), scene);
                root.name = stage + " Story";
            }
            var player = root.GetComponent<NarrativePlayer>();
            var story = root.GetComponent<LevelNarrative>();
            if (story == null) story = stage switch
            {
                "Day1" => root.AddComponent<Day1Narrative>(),
                "Day2" => root.AddComponent<Day2Narrative>(),
                "Day3" => root.AddComponent<Day3Narrative>(),
                "Day5" => root.AddComponent<Day5Narrative>(),
                _ => throw new ArgumentException("Unsupported story stage: " + stage)
            };
            Set(story, "player", player);
            Set(story, "actor", actor);
            var data = source["sequences"].Where(s => (string)s["stage"] == stage).ToArray();
            var settings = new SerializedObject(story);
            var entries = settings.FindProperty("entries");
            entries.arraySize = data.Length;
            for (int i = 0; i < data.Length; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                string id = (string)data[i]["id"];
                entry.FindPropertyRelative("id").stringValue = id;
                entry.FindPropertyRelative("sequence").objectReferenceValue = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(SequencePath(id));
                entry.FindPropertyRelative("onEnter").boolValue = (bool?)data[i]["onEnter"] ?? false;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            var cues = root.GetComponent<NarrativeCharacterCues>();
            if (cues == null) cues = root.AddComponent<NarrativeCharacterCues>();
            Set(cues, "player", player);
            Set(cues, "actor", actor);
            Set(cues, "visual", actor.GetComponentInChildren<RunnerAnimator>(true));
            if (story is Day3Narrative day3)
            {
                ConfigureDay3Story(scene, day3, cues);
                return;
            }
            var caption = EnsureCaption(root);
            Set(story, "caption", caption);
            if (stage == "Day1")
            {
                Set(cues, "roomCamera", Find<RoomCameraController>(scene).Single());
                Set(cues, "focusSequence", AssetDatabase.LoadAssetAtPath<NarrativeSequence>(SequencePath("day1.arrival")));
                EnsureTunnelDialogueArea(root, story, Find<StageSecretTunnel>(scene).Single());
                Set(story, "cardPlayers", Find<TunnelCardPlayers>(scene).Single());
                var glass = Find<Collider2D>(scene).Where(c => c.name.StartsWith("Glass ")).OrderBy(c => c.bounds.min.x).First();
                float stop = glass.bounds.min.x - actor.GetComponent<Collider2D>().bounds.extents.x - 0.16f;
                float desiredStart = stop - 0.55f;
                if (actor.transform.position.x > desiredStart + 0.001f)
                {
                    float delta = desiredStart - actor.transform.position.x;
                    actor.transform.position += Vector3.right * delta;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(actor.transform);
                    var progress = new SerializedObject(actor.GetComponent<LevelProgressController>());
                    var start = (Transform)progress.FindProperty("start").objectReferenceValue;
                    if (start != actor.transform)
                    {
                        start.position += Vector3.right * delta;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(start);
                    }
                }
                settings = new SerializedObject(cues);
                settings.FindProperty("walkStopX").floatValue = stop;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Set(cues, "exclamation", EnsureExclamation(actor));
            }
            else if (story is Day2Narrative day2)
            {
                ConfigureFirstDrinkTutorial(scene, day2);
                Set(story, "firstBottle", Find<Day3Bottle>(scene).OrderBy(b => b.transform.position.x).First());
                Set(story, "firstChangedGround", Find<WorldStageObject>(scene).Where(w => w.Content != null && w.Content.activeSelf)
                    .OrderBy(w => w.transform.position.x).First());
                var npcs = Find<Animator>(scene);
                var drunk = npcs.Single(n => n.name == "Drunk").transform.Find("Visual").gameObject;
                AddContact(drunk, caption, "day2.drunk-contact", false);
                var sisterRoot = npcs.Single(n => n.name == "Amitabha Sister").gameObject;
                AddContact(sisterRoot.transform.Find("Visual").gameObject, caption, "day2.sister-contact", true);
                ConfigureSisterBubble(sisterRoot);
            }
        }

        private static void ConfigureDay3Story(Scene scene, Day3Narrative story, NarrativeCharacterCues cues)
        {
            var room = Find<Day3Room>(scene).Single(data => data.id == "L3-0");
            var bottle = room.transform.Find("Static/" + StoryBottleName).GetComponent<Day3AnchorBottle>();
            Set(story, "storyBottle", bottle);
            Set(story, "bodies", story.Actor.GetComponent<Day3BodyController>());
            Set(cues, "roomCamera", Find<RoomCameraController>(scene).Single());
            Set(cues, "focusSequence", AssetDatabase.LoadAssetAtPath<NarrativeSequence>(SequencePath(Day3Narrative.BottleStory)));

            var walk = new SerializedObject(cues);
            walk.FindProperty("walkStopX").floatValue = bottle.transform.position.x - 1.55f;
            walk.FindProperty("walkSpeed").floatValue = 3.6f;
            walk.ApplyModifiedPropertiesWithoutUndo();

            Transform canvas = story.transform.Find("Dialogue Canvas");
            var blackout = canvas.Find("Blackout");
            if (blackout == null)
            {
                var shade = Child("Blackout", canvas, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                FitRect(shade.rectTransform, Vector2.zero, Vector2.one);
                shade.color = Color.black;
                shade.raycastTarget = false;
                shade.gameObject.SetActive(false);
                blackout = shade.transform;
            }
            Set(story, "blackout", blackout.gameObject);

            var collapse = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/RunnerFall.anim");
            var card = ConfigureSkillCard(story.Player, "Shadow Skill Card", collapse);
            FitRect((RectTransform)card.transform, new Vector2(0.12f, 0.29f), new Vector2(0.88f, 0.71f));
            card.Body.enableAutoSizing = true;
            card.Body.fontSizeMin = 36;
            card.Body.fontSizeMax = 48;
        }

        private static DialogueView ConfigureSkillCard(NarrativePlayer player, string name, AnimationClip animation)
        {
            Transform safeArea = player.transform.Find("Dialogue Canvas/Safe Area");
            var card = safeArea.Find(name);
            if (card == null)
            {
                card = Object.Instantiate(safeArea.Find("Dialogue Panel").gameObject, safeArea).transform;
                card.name = name;
                card.GetComponent<CanvasGroup>().alpha = 0f;
                FitRect((RectTransform)card, new Vector2(0.25f, 0.32f), new Vector2(0.75f, 0.68f));
                var title = card.Find("Speaker").GetComponent<TMP_Text>();
                FitRect(title.rectTransform, new Vector2(0.26f, 0.62f), new Vector2(0.92f, 0.85f));
                title.fontSize = 54;
                var instruction = card.Find("Dialogue").GetComponent<TMP_Text>();
                FitRect(instruction.rectTransform, new Vector2(0.26f, 0.20f), new Vector2(0.92f, 0.62f));
                instruction.fontSize = 50;
                FitRect((RectTransform)card.Find("Continue Arrow"), new Vector2(0.88f, 0.10f), new Vector2(0.93f, 0.22f));
            }
            var icon = (card.Find("Skill Icon") ?? card.Find("Shadow"))?.GetComponent<UnityEngine.UI.Image>();
            if (icon == null)
            {
                icon = Child("Skill Icon", card, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
                FitRect(icon.rectTransform, new Vector2(0.07f, 0.25f), new Vector2(0.24f, 0.75f));
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            var view = card.GetComponent<DialogueView>();
            var binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            var frames = AnimationUtility.GetObjectReferenceCurve(animation, binding);
            icon.sprite = (Sprite)frames[0].value;
            var settings = new SerializedObject(view);
            settings.FindProperty("illustration").objectReferenceValue = icon;
            settings.FindProperty("illustrationDuration").floatValue = animation.length;
            var timeline = settings.FindProperty("illustrationFrames");
            timeline.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++)
            {
                var frame = timeline.GetArrayElementAtIndex(i);
                frame.FindPropertyRelative("sprite").objectReferenceValue = frames[i].value;
                frame.FindPropertyRelative("time").floatValue = frames[i].time;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            Set(player, "cardView", view);
            return view;
        }

        private static void FitRect(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        [MenuItem("Over My Dead Body/Narrative/Install First Drink Tutorial")]
        public static string InstallFirstDrinkTutorial()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            const string path = "Assets/Scenes/Day2.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (!opened && scene.isDirty) throw new InvalidOperationException("Save scene changes before installing: " + path);
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var story = Find<Day2Narrative>(scene).Single();
                ConfigureFirstDrinkTutorial(scene, story);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + path);
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            return "Installed the first-bottle K tutorial and Training Left landing target in Day2.";
        }

        private static void ConfigureFirstDrinkTutorial(Scene scene, Day2Narrative story)
        {
            var root = story.gameObject;
            var actor = story.Actor;
            var fart = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/RunnerFart.anim");
            ConfigureSkillCard(story.Player, "Fart Skill Card", fart);

            var settings = new SerializedObject(story);
            var captions = settings.FindProperty("captions");
            for (int i = captions.arraySize - 1; i >= 0; i--)
                if (captions.GetArrayElementAtIndex(i).FindPropertyRelative("cue").stringValue == "hint.skill")
                    captions.DeleteArrayElementAtIndex(i);
            settings.ApplyModifiedPropertiesWithoutUndo();

            var tutorial = root.GetComponent<FirstDrinkTutorial>();
            if (tutorial == null) tutorial = root.AddComponent<FirstDrinkTutorial>();
            Set(tutorial, "player", story.Player);
            Set(tutorial, "sequence", AssetDatabase.LoadAssetAtPath<NarrativeSequence>(SequencePath("day2.first-bottle")));
            Set(tutorial, "actor", actor);
            Set(tutorial, "visual", actor.GetComponentInChildren<RunnerAnimator>(true));
            Set(tutorial, "roomCamera", Find<RoomCameraController>(scene).Single());
            Set(tutorial, "thoughtFrame", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Dialogue/DialogueFrame.asset"));
            Set(tutorial, "landingPlatform", Find<Collider2D>(scene).Single(c => c.name == "Training Left" && !c.isTrigger));
            var existing = root.transform.Find("Dialogue Canvas/Safe Area/First Drink Prompt");
            if (existing != null)
            {
                Set(tutorial, "prompt", existing.GetComponent<CanvasGroup>());
                var instruction = existing.Find("Instruction").GetComponent<TMP_Text>();
                Set(tutorial, "promptText", instruction);
                ConfigureTutorialKeyPrompt(tutorial, existing.gameObject, instruction);
                return;
            }
            var panel = Child("First Drink Prompt", root.transform.Find("Dialogue Canvas/Safe Area"),
                typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.18f, 0.70f);
            rect.anchorMax = new Vector2(0.82f, 0.70f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0, 128);
            rect.anchoredPosition = Vector2.zero;
            var group = panel.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;
            var image = panel.GetComponent<Image>();
            image.color = new Color(0.025f, 0.04f, 0.09f, 0.9f);
            image.raycastTarget = false;
            var label = Child("Instruction", panel.transform, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(24, 12);
            label.rectTransform.offsetMax = new Vector2(-24, -12);
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NarrativeInstaller.FontPath);
            label.fontSize = 64;
            label.color = Color.white;
            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = "按一下  [ K ]  放屁！";
            Set(tutorial, "prompt", group);
            Set(tutorial, "promptText", label);
            ConfigureTutorialKeyPrompt(tutorial, panel, label);
        }

        private static void ConfigureTutorialKeyPrompt(FirstDrinkTutorial tutorial, GameObject panel, TMP_Text instruction)
        {
            var existing = panel.transform.Find("Key Press");
            if (existing != null)
            {
                Set(tutorial, "keyPrompt", existing.gameObject);
                Set(tutorial, "keyGlyph", existing.GetComponentInChildren<UnityEngine.UI.Text>(true));
                return;
            }
            var row = Child("Key Press", panel.transform, typeof(RectTransform), typeof(UnityEngine.UI.HorizontalLayoutGroup));
            var rect = row.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(24, 8);
            rect.offsetMax = new Vector2(-24, -8);
            var layout = row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 20;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            TutorialKeyLabel("Press", "按一下", row.transform, instruction);
            var hint = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Presentation/KeyHints/UI Key Hint.prefab"), row.transform);
            hint.name = "Animated Key";
            hint.GetComponent<RectTransform>().sizeDelta = new Vector2(112, 112);
            var glyph = hint.GetComponentInChildren<UnityEngine.UI.Text>(true);
            glyph.text = "K";
            glyph.resizeTextForBestFit = true;
            glyph.resizeTextMinSize = 16;
            glyph.resizeTextMaxSize = 42;
            PrefabUtility.RecordPrefabInstancePropertyModifications(hint);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hint.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(glyph);
            TutorialKeyLabel("Action", "放屁！", row.transform, instruction);
            Set(tutorial, "keyPrompt", row);
            Set(tutorial, "keyGlyph", glyph);
            row.SetActive(false);
        }

        private static void TutorialKeyLabel(string name, string value, Transform parent, TMP_Text style)
        {
            var label = Child(name, parent, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.rectTransform.sizeDelta = new Vector2(192, 104);
            label.font = style.font;
            label.fontSize = style.fontSize;
            label.color = style.color;
            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = value;
        }

        [MenuItem("Over My Dead Body/Narrative/Separate Tunnel Triggers")]
        public static string SeparateTunnelTriggers()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            const string path = "Assets/Scenes/Day1.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (!opened && scene.isDirty) throw new InvalidOperationException("Save Day1 before changing its trigger wiring.");
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var story = Find<Day1Narrative>(scene).Single();
                var trigger = EnsureTunnelDialogueArea(story.gameObject, story, Find<StageSecretTunnel>(scene).Single());
                EditorSceneManager.SaveScene(scene);
                return trigger.name;
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static LevelNarrativeTrigger EnsureTunnelDialogueArea(GameObject root, LevelNarrative story, StageSecretTunnel reveal)
        {
            var existing = root.transform.Find("Tunnel Dialogue Trigger");
            GameObject areaObject;
            if (existing == null)
            {
                areaObject = Child("Tunnel Dialogue Trigger", root.transform, typeof(BoxCollider2D), typeof(LevelNarrativeTrigger));
                Bounds outer = reveal.GetComponent<BoxCollider2D>().bounds;
                areaObject.transform.position = outer.center;
                var collider = areaObject.GetComponent<BoxCollider2D>();
                collider.isTrigger = true;
                collider.size = new Vector2(Mathf.Max(0.5f, outer.size.x - 1.5f), outer.size.y);
            }
            else areaObject = existing.gameObject;
            var trigger = areaObject.GetComponent<LevelNarrativeTrigger>();
            if (trigger == null) trigger = areaObject.AddComponent<LevelNarrativeTrigger>();
            Set(trigger, "story", story);
            var settings = new SerializedObject(trigger);
            settings.FindProperty("entryId").stringValue = "day1.tunnel";
            settings.ApplyModifiedPropertiesWithoutUndo();
            // Existing position, size and full-entry policy belong to the scene author.
            return trigger;
        }

        private static NarrativeCaption EnsureCaption(GameObject parent)
        {
            var existing = parent.GetComponentInChildren<NarrativeCaption>(true);
            if (existing != null) return existing;
            var root = Child("Story Captions", parent.transform, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            root.GetComponent<Canvas>().sortingOrder = 220;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var panel = Child("Caption Panel", root.transform, typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(NarrativeCaption));
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(0.5f, 1);
            rect.offsetMin = new Vector2(40, -380); rect.offsetMax = new Vector2(-40, -80);
            var group = panel.GetComponent<CanvasGroup>();
            group.alpha = 0; group.interactable = group.blocksRaycasts = false;
            var image = panel.GetComponent<Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Dialogue/DialogueFrame.asset");
            image.type = Image.Type.Sliced; image.raycastTarget = false;
            var text = Child("Caption", panel.transform, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(90, 40); text.rectTransform.offsetMax = new Vector2(-90, -40);
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NarrativeInstaller.FontPath);
            text.fontSize = 64; text.color = Color.white; text.enableAutoSizing = false;
            text.richText = false; text.raycastTarget = false; text.overflowMode = TextOverflowModes.Page;
            text.textWrappingMode = TextWrappingModes.Normal;
            var caption = panel.GetComponent<NarrativeCaption>();
            Set(caption, "group", group); Set(caption, "text", text);
            return caption;
        }

        private static GameObject EnsureExclamation(PlatformerMotor actor)
        {
            var existing = actor.transform.Find("Story Exclamation");
            if (existing != null) return existing.gameObject;
            var root = Child("Story Exclamation", actor.transform, typeof(RectTransform), typeof(TextMeshPro));
            root.transform.localPosition = new Vector3(0, 1.7f, 0);
            root.transform.localScale = Vector3.one * 0.15f;
            var text = root.GetComponent<TextMeshPro>();
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NarrativeInstaller.FontPath);
            text.fontSize = 64; text.text = "！"; text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center; text.rectTransform.sizeDelta = new Vector2(12, 12);
            text.sortingOrder = 100;
            root.SetActive(false);
            return root;
        }

        private static void AddContact(GameObject visual, NarrativeCaption caption, string id, bool hazard)
        {
            if (hazard)
            {
                var body = visual.GetComponent<Rigidbody2D>();
                if (body == null) body = visual.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic; body.gravityScale = 0;
                var collider = visual.GetComponent<BoxCollider2D>();
                if (collider == null) collider = visual.AddComponent<BoxCollider2D>();
                collider.isTrigger = true; collider.size = new Vector2(0.8f, 1.7f); collider.offset = new Vector2(0, 0.85f);
                if (visual.GetComponent<LevelTrigger>() == null) visual.AddComponent<LevelTrigger>();
            }
            var contact = visual.GetComponent<NarrativeContactCaption>();
            if (contact == null) contact = visual.AddComponent<NarrativeContactCaption>();
            Set(contact, "caption", caption);
            Set(contact, "sequence", AssetDatabase.LoadAssetAtPath<NarrativeSequence>(SequencePath(id)));
        }
        private static void ConfigureSisterBubble(GameObject root)
        {
            var text = root.GetComponentInChildren<UnityEngine.UI.Text>(true);
            if (text == null) return;
            text.text = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(SequencePath("day2.sister-bubble")).GetStep(0).text;
            text.font = AssetDatabase.LoadAssetAtPath<Font>(NarrativeInstaller.FontSource);
            text.fontSize = 62; text.color = new Color(0.18f, 0.14f, 0.22f); text.resizeTextForBestFit = false;
            var bubble = text.GetComponentInParent<Canvas>();
            bubble.GetComponent<RectTransform>().sizeDelta = new Vector2(400, 160);
            var art = bubble.GetComponentInChildren<Image>(true);
            art.sprite = NpcPrefabBuilder.SisterBubbleSprite();
            art.color = Color.white;
            foreach (Object value in new Object[] { text, bubble.GetComponent<RectTransform>(), art })
            { EditorUtility.SetDirty(value); PrefabUtility.RecordPrefabInstancePropertyModifications(value); }
        }

        [MenuItem("Over My Dead Body/Narrative/Install Shared Intro Dialogue")]
        public static void InstallOpening()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            const string path = "Assets/Prefabs/OMDB_InteractiveIntro.prefab";
            Backup(path);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                IntroStageBuilder.ConfigurePresentation(root.GetComponent<IntroStage>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        private static GameObject Child(string name, Transform parent, params Type[] components)
        {
            var root = new GameObject(name, components);
            SceneManager.MoveGameObjectToScene(root, parent.gameObject.scene);
            root.transform.SetParent(parent, false);
            return root;
        }
        private static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Backup(string path)
        {
            string destination = "verification/story-dialogue/before/" + path;
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            if (!File.Exists(destination)) File.Copy(path, destination);
        }
    }
}
