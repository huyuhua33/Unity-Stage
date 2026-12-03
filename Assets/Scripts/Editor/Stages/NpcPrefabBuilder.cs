using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace OverMyDeadBody.Editor
{
    public static class NpcPrefabBuilder
    {
        public const string BeerSpritePath = "Assets/Art/Props/Beer.png";
        public const string DrunkPrefabPath = "Assets/Prefabs/NPCs/Drunk.prefab";
        public const string SisterPrefabPath = "Assets/Prefabs/NPCs/Amitabha Sister.prefab";
        public const string VomitOfficeWorkerPrefabPath = "Assets/Prefabs/NPCs/Vomit Office Worker.prefab";
        private const string ArtRoot = "Assets/Art/Characters/NPCs/";
        private const string AnimationRoot = "Assets/Animation/NPCs/";

        [MenuItem("Over My Dead Body/NPCs/Build Prefabs and Update Day2")]
        public static void BuildFromMenu() => Debug.Log(BuildAndUpdateDay2());

        [MenuItem("Over My Dead Body/NPCs/Update Sister Speech Bubble")]
        public static void UpdateSpeechFromMenu() => Debug.Log(UpdateSisterSpeechBubble());

        [MenuItem("Over My Dead Body/NPCs/Update Drunk Movement")]
        public static void UpdateDrunkFromMenu() => Debug.Log(UpdateDrunkMovement());

        [MenuItem("Over My Dead Body/NPCs/Update Drunk Contact")]
        public static void UpdateDrunkContactFromMenu() => Debug.Log(UpdateDrunkContact());

        public static string UpdateDrunkContact()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play mode before updating the NPC Prefab.");
            var root = PrefabUtility.LoadPrefabContents(DrunkPrefabPath);
            try
            {
                ConfigureDrunkContact(root);
                PrefabUtility.SaveAsPrefabAsset(root, DrunkPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
            return "Drunk contact now triggers the shared obstacle/checkpoint respawn; the trigger follows the animated body in the physics update.";
        }

        public static string UpdateDrunkMovement()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play mode before updating the NPC animation.");
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationRoot + "DrunkLoop.anim");
            if (clip == null) throw new InvalidOperationException("Build the Drunk NPC Prefab first.");
            BuildDrunkMotion(clip);
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
            return "Updated Drunk Prefab animation: slow uneven steps, pauses with held feet, short backsteps, gentle sway and bounded turns.";
        }

        public static string UpdateSisterSpeechBubble()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play mode before updating the NPC Prefab.");
            var root = PrefabUtility.LoadPrefabContents(SisterPrefabPath);
            try
            {
                BuildSpeechBubble(root);
                PrefabUtility.SaveAsPrefabAsset(root, SisterPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
            return "Updated 阿彌陀佛 speech to repeat: visible for 2 seconds, quiet for 3 seconds, following the cycling visual without mirrored text.";
        }

        public static string BuildAndUpdateDay2()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play mode before updating NPC Prefabs.");
            var scene = SceneManager.GetActiveScene();
            if (scene.isDirty)
                throw new InvalidOperationException("Save the current scene before updating NPC Prefabs.");

            BuildAssets();
            foreach (int room in new[] { 0, 5 })
            {
                string path = $"Assets/Prefabs/Day2/Rooms/Street {room + 1:00}.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    PopulateRoom(root, room);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            AssetDatabase.SaveAssets();
            if (scene.path == Day2Builder.ScenePath)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            SceneView.RepaintAll();
            return "Built Drunk and Amitabha Sister animated NPC Prefabs at the authored Day2 reference positions in rooms 5 and 8, and shared the specified Beer sprite across Day2/Day3 pickups. Fart remains player-ability art.";
        }

        public static void BuildAssets()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string path in Directory.GetFiles(ArtRoot, "*.png", SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/')).Append(BeerSpritePath))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 64f;
                importer.maxTextureSize = 512;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }

            Folder(AnimationRoot.TrimEnd('/'));
            Folder("Assets/Prefabs/NPCs");
            BuildNpc("Drunk", DrunkPrefabPath, false);
            BuildNpc("AmitabhaSister", SisterPrefabPath, true);
            foreach (string path in new[] { "Assets/Prefabs/Day2/Props/Beer Pickup.prefab", "Assets/Prefabs/Day3/Bottle.prefab" })
                UpdateBeer(path);
            AssetDatabase.SaveAssets();
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void BuildNpc(string family, string prefabPath, bool cycling)
        {
            string clipPath = AnimationRoot + family + "Loop.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            clip.ClearCurves();
            // The supplied GIF references hold each frame for 130 milliseconds.
            const float frameSeconds = 0.13f;
            clip.frameRate = 1f / frameSeconds;
            int count = cycling ? 64 : 8;
            var frames = new ObjectReferenceKeyframe[count + 1];
            for (int i = 0; i <= count; i++)
            {
                frames[i] = new ObjectReferenceKeyframe
                {
                    time = i * frameSeconds,
                    value = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}{family}/Frame{i % 8 + 1:00}.png")
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("Visual", typeof(SpriteRenderer), "m_Sprite"), frames);
            if (cycling)
            {
                // Render-only street traffic: the complete sprite rides between two clear road points.
                float halfPeriod = count * frameSeconds * 0.5f;
                float velocity = 3.75f / halfPeriod;
                AnimationUtility.SetEditorCurve(clip,
                    EditorCurveBinding.FloatCurve("Visual", typeof(Transform), "m_LocalPosition.x"),
                    new AnimationCurve(new Keyframe(0f, 0f, -velocity, velocity),
                        new Keyframe(halfPeriod, 3.75f, velocity, -velocity),
                        new Keyframe(halfPeriod * 2f, 0f, -velocity, velocity)));
                AnimationUtility.SetEditorCurve(clip,
                    EditorCurveBinding.FloatCurve("Visual", typeof(SpriteRenderer), "m_FlipX"),
                    new AnimationCurve(new Keyframe(0f, 0f, float.PositiveInfinity, float.PositiveInfinity),
                        new Keyframe(halfPeriod, 1f, float.PositiveInfinity, float.PositiveInfinity),
                        new Keyframe(halfPeriod * 2f, 0f, float.PositiveInfinity, float.PositiveInfinity)));
            }
            else BuildDrunkMotion(clip);
            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
            EditorUtility.SetDirty(clip);

            string controllerPath = AnimationRoot + family + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            var state = machine.states.FirstOrDefault(s => s.state.name == "Loop").state;
            if (state == null) state = machine.AddState("Loop");
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(controller);

            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            SceneManager.MoveGameObjectToScene(root, scene);
            try
            {
                var visualObject = new GameObject("Visual", typeof(SpriteRenderer));
                SceneManager.MoveGameObjectToScene(visualObject, scene);
                visualObject.transform.SetParent(root.transform, false);
                var visual = visualObject.GetComponent<SpriteRenderer>();
                visual.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}{family}/Frame01.png");
                visual.sharedMaterial = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/StageOne/Presentation/Office Backgrounds.prefab")
                    .GetComponentInChildren<SpriteRenderer>().sharedMaterial;
                visual.sortingOrder = 25;
                var animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (cycling) BuildSpeechBubble(root);
                else ConfigureDrunkContact(root);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void ConfigureDrunkContact(GameObject root)
        {
            var visual = root.transform.Find("Visual");
            if (visual == null) throw new InvalidOperationException("Drunk NPC is missing its Visual child.");
            // Put the body and trigger on the moving visual, not on the stationary placement anchor.
            var body = visual.GetComponent<Rigidbody2D>();
            if (body == null) body = visual.gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            var zone = visual.GetComponent<LevelTrigger>();
            if (zone == null) zone = visual.gameObject.AddComponent<LevelTrigger>();
            var settings = new SerializedObject(zone);
            settings.FindProperty("kind").enumValueIndex = (int)LevelTrigger.Kind.Hazard;
            settings.FindProperty("character").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var trigger = visual.GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(0.7f, 1.72f);
            trigger.offset = new Vector2(0f, 0.9f);
            var animator = root.GetComponent<Animator>();
            animator.updateMode = AnimatorUpdateMode.Fixed;
            animator.animatePhysics = true;
        }

        private static void BuildDrunkMotion(AnimationClip clip)
        {
            // Stop/start timing shares one clip with foot poses, preventing walking in place during rests.
            var walks = new[]
            {
                (start: 0f, end: 2.8f, from: 0f, to: 1.05f),
                (start: 4.4f, end: 5.8f, from: 1.05f, to: 0.45f),
                (start: 7f, end: 10f, from: 0.45f, to: -1.1f),
                (start: 12f, end: 14.2f, from: -1.1f, to: -0.3f),
                (start: 15.6f, end: 17.4f, from: -0.3f, to: 0f)
            };
            var sprites = Enumerable.Range(1, 8)
                .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}Drunk/Frame{i:00}.png")).ToArray();
            var frames = new System.Collections.Generic.List<ObjectReferenceKeyframe>();
            var position = new AnimationCurve();
            var facing = new AnimationCurve();
            int frame = 0;
            clip.ClearCurves();
            clip.frameRate = 1f / 0.13f;
            foreach (var walk in walks)
            {
                // Zero end tangents produce a hesitant acceleration and a complete stop at each rest.
                position.AddKey(new Keyframe(walk.start, walk.from, 0f, 0f));
                position.AddKey(new Keyframe(walk.end, walk.to, 0f, 0f));
                facing.AddKey(new Keyframe(walk.start, walk.to < walk.from ? 1f : 0f,
                    float.PositiveInfinity, float.PositiveInfinity));
                for (float time = walk.start; time < walk.end - 0.001f; time += 0.13f)
                    frames.Add(new ObjectReferenceKeyframe { time = time, value = sprites[frame++ % 8] });
                frames.Add(new ObjectReferenceKeyframe { time = walk.end, value = sprites[5] });
            }
            position.AddKey(new Keyframe(20f, 0f, 0f, 0f));
            facing.AddKey(new Keyframe(20f, 0f, float.PositiveInfinity, float.PositiveInfinity));
            frames.Add(new ObjectReferenceKeyframe { time = 20f, value = sprites[0] });
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("Visual", typeof(Transform), "m_LocalPosition.x"), position);
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("Visual", typeof(SpriteRenderer), "m_FlipX"), facing);
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("Visual", typeof(SpriteRenderer), "m_Sprite"), frames.ToArray());

            var sway = new AnimationCurve();
            for (int i = 0; i <= 200; i++)
            {
                float time = i * 0.1f;
                bool moving = walks.Any(walk => time >= walk.start && time < walk.end);
                float angle = (3f * Mathf.Sin(time * Mathf.PI * 2f / 1.25f)
                    + 0.8f * Mathf.Sin(time * Mathf.PI * 2f / 4f)) * (moving ? 1f : 0.55f);
                sway.AddKey(new Keyframe(time, angle));
            }
            for (int i = 0; i < sway.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(sway, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(sway, i, AnimationUtility.TangentMode.ClampedAuto);
            }
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("Visual", typeof(Transform), "localEulerAnglesRaw.z"), sway);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }

        private static GameObject UiChild(string name, Transform parent, Type component)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing.gameObject;
            var child = new GameObject(name, typeof(RectTransform), component);
            SceneManager.MoveGameObjectToScene(child, parent.gameObject.scene);
            child.transform.SetParent(parent, false);
            return child;
        }

        internal static Sprite SisterBubbleSprite() => AssetDatabase.LoadAllAssetsAtPath("Assets/Import/D2/思考泡泡.png")
            .OfType<Sprite>().Single(sprite => sprite.name == "思考泡泡_1");

        private static void BuildSpeechBubble(GameObject root)
        {
            var visual = root.transform.Find("Visual");
            if (visual == null) throw new InvalidOperationException("Sister NPC is missing its Visual child.");
            // Only SpriteRenderer.flipX is animated, so child UI follows the ride without mirrored text.
            var bubble = UiChild("Speech Bubble", visual, typeof(Canvas));
            var canvas = bubble.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 60;
            var rect = bubble.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(320f, 128f);
            rect.localPosition = new Vector3(0f, 2.7f, 0f);
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one * 0.01f;
            var scaler = bubble.GetComponent<UnityEngine.UI.CanvasScaler>();
            if (scaler == null) scaler = bubble.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 4f;

            var image = UiChild("Bubble Art", bubble.transform, typeof(UnityEngine.UI.Image))
                .GetComponent<UnityEngine.UI.Image>();
            image.sprite = SisterBubbleSprite();
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;

            var text = UiChild("Speech Text", bubble.transform, typeof(UnityEngine.UI.Text))
                .GetComponent<UnityEngine.UI.Text>();
            text.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Naikai/NaikaiFont-Bold.ttf");
            text.text = "阿彌陀佛";
            text.fontSize = 46;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.18f, 0.14f, 0.22f);
            text.supportRichText = false;
            text.raycastTarget = false;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(22f, 34f);
            text.rectTransform.offsetMax = new Vector2(-22f, -14f);
            BuildSpeechTiming(bubble);
        }

        private static void BuildSpeechTiming(GameObject bubble)
        {
            var group = bubble.GetComponent<CanvasGroup>();
            if (group == null) group = bubble.AddComponent<CanvasGroup>();
            group.alpha = 1f; // Keep the authored bubble visible while editing the Prefab.
            group.interactable = false;
            group.blocksRaycasts = false;

            Folder(AnimationRoot.TrimEnd('/'));
            string clipPath = AnimationRoot + "AmitabhaSpeechLoop.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            clip.ClearCurves();
            clip.frameRate = 30f;
            var opacity = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1f),
                new Keyframe(1.85f, 1f), new Keyframe(2f, 0f), new Keyframe(5f, 0f));
            for (int i = 0; i < opacity.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(opacity, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(opacity, i, AnimationUtility.TangentMode.Linear);
            }
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve(string.Empty, typeof(CanvasGroup), "m_Alpha"), opacity);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);

            string controllerPath = AnimationRoot + "AmitabhaSpeech.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            var state = machine.states.FirstOrDefault(s => s.state.name == "Speak and Pause").state;
            if (state == null) state = machine.AddState("Speak and Pause");
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(controller);

            // A separate UI Animator keeps the speech cadence independent of the bicycle's patrol loop.
            var animator = bubble.GetComponent<Animator>();
            if (animator == null) animator = bubble.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        private static void UpdateBeer(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var visual = root.GetComponentInChildren<SpriteRenderer>(true);
                float height = visual.sprite.bounds.size.y * Mathf.Abs(visual.transform.localScale.y);
                visual.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BeerSpritePath);
                float scale = height / visual.sprite.bounds.size.y;
                visual.transform.localScale = new Vector3(scale, scale, 1f);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        public static void PopulateFactoryEntrance(Transform room)
        {
            const string name = "Vomit Office Worker";
            if (room.Find(name) != null)
                return;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VomitOfficeWorkerPrefabPath);
            var npc = (GameObject)PrefabUtility.InstantiatePrefab(prefab, room);
            npc.transform.localPosition = new Vector3(15.3125f, 1.25f, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(npc.transform);
        }

        public static void PopulateRoom(GameObject room, int index)
        {
            var placements = JObject.Parse(File.ReadAllText("Assets/Settings/Day2/Layout.json"))["npcs"]
                .OfType<JObject>().Where(n => Mathf.FloorToInt((float)n["x"] / 1280f) == index).ToArray();
            if (placements.Length == 0) return;
            var parent = room.transform.Find("Street NPCs");
            if (parent == null)
            {
                var group = new GameObject("Street NPCs");
                SceneManager.MoveGameObjectToScene(group, room.scene);
                group.transform.SetParent(room.transform, false);
                parent = group.transform;
            }
            foreach (var placement in placements)
            {
                string name = (string)placement["name"];
                if (parent.Find(name) != null) continue;
                var npc = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>((string)placement["prefab"]), room.scene);
                npc.name = name;
                npc.transform.SetParent(parent, false);
                npc.transform.localPosition = new Vector3(((float)placement["x"] - index * 1280f) / 64f,
                    (float)placement["y"] / 64f, 0f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(npc.transform);
            }
        }
    }
}
