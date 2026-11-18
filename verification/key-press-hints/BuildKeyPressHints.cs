using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Generated art stays in Assets/Art; this repeatable importer is outside runtime assemblies.
public static class BuildKeyPressHints
{
    private const string Art = "Assets/Art/UI/KeyHints/";
    private const string Prefabs = "Assets/Prefabs/Presentation/KeyHints/";
    private const string Animation = "Assets/Animation/KeyHints/";
    private static readonly float[] Times = { 0f, .30f, .40f, .60f, .80f };
    private static readonly int[] Frames = { 0, 1, 2, 3, 0 };
    private static readonly float[] GlyphY = { 12f, 6f, -8f, 6f, 12f };

    public static string Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Import key hints outside Play mode.");
        Directory.CreateDirectory(Prefabs);
        Directory.CreateDirectory(Animation);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        foreach (var path in Directory.GetFiles(Art, "*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 128f;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        var sprites = Enumerable.Range(1, 4)
            .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>(Art + "key-press-" + i + ".png")).ToArray();
        if (sprites.Any(s => s == null)) throw new InvalidOperationException("Missing processed key frame.");
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Animation + "KeyPressLoop.anim");
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, Animation + "KeyPressLoop.anim");
        }
        clip.name = "KeyPressLoop";
        clip.frameRate = 100f;
        clip.wrapMode = WrapMode.Loop;
        AnimationUtility.SetObjectReferenceCurve(clip,
            EditorCurveBinding.PPtrCurve("Keycap", typeof(UnityEngine.UI.Image), "m_Sprite"),
            Times.Select((time, i) => new ObjectReferenceKeyframe { time = time, value = sprites[Frames[i]] }).ToArray());
        var positions = new AnimationCurve(Times.Select((time, i) =>
            new Keyframe(time, GlyphY[i], float.PositiveInfinity, float.PositiveInfinity)).ToArray());
        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve("Glyph", typeof(RectTransform), "m_AnchoredPosition.y"), positions);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        settings.stopTime = .80f;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Animation + "KeyPressLoop.controller");
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(Animation + "KeyPressLoop.controller");
        var machine = controller.layers[0].stateMachine;
        var state = machine.states.FirstOrDefault(s => s.state.name == "Press and Release").state;
        if (state == null) state = machine.AddState("Press and Release");
        state.motion = clip;
        machine.defaultState = state;
        EditorUtility.SetDirty(controller);

        var ui = MakeKey("UI Key Hint", "E", sprites[0], controller);
        try { PrefabUtility.SaveAsPrefabAsset(ui, Prefabs + "UI Key Hint.prefab"); }
        finally { UnityEngine.Object.DestroyImmediate(ui); }

        var names = new[] { "Left", "Right", "Up", "Down", "Jump", "Drink", "Sober", "Skill", "Restart" };
        var glyphs = new[] { "←", "→", "↑", "↓", "Space", "E", "K", "J", "R" };
        for (int i = 0; i < names.Length; i++)
        {
            var world = MakeWorld("Key Hint " + names[i], glyphs[i], sprites[0], controller);
            try { PrefabUtility.SaveAsPrefabAsset(world, Prefabs + world.name + ".prefab"); }
            finally { UnityEngine.Object.DestroyImmediate(world); }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        return Verify();
    }

    private static GameObject MakeKey(string name, string glyph, Sprite sprite, RuntimeAnimatorController controller)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Animator));
        ((RectTransform)root.transform).sizeDelta = new Vector2(128f, 128f);
        var image = new GameObject("Keycap", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        image.transform.SetParent(root.transform, false);
        var face = image.GetComponent<UnityEngine.UI.Image>();
        face.sprite = sprite;
        face.raycastTarget = false;
        face.preserveAspect = true;
        face.rectTransform.anchorMin = Vector2.zero;
        face.rectTransform.anchorMax = Vector2.one;
        face.rectTransform.sizeDelta = Vector2.zero;
        var label = new GameObject("Glyph", typeof(RectTransform), typeof(UnityEngine.UI.Text));
        label.transform.SetParent(root.transform, false);
        var text = label.GetComponent<UnityEngine.UI.Text>();
        text.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Naikai/NaikaiFont-Bold.ttf");
        text.text = glyph;
        text.fontSize = glyph == "Space" ? 23 : 42;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(.14f, .13f, .25f, 1f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.rectTransform.sizeDelta = new Vector2(84f, 54f);
        text.rectTransform.anchoredPosition = new Vector2(0f, GlyphY[0]);
        var animator = root.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return root;
    }

    private static GameObject MakeWorld(string name, string glyph, Sprite sprite, RuntimeAnimatorController controller)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 40;
        ((RectTransform)root.transform).sizeDelta = new Vector2(128f, 128f);
        root.transform.localScale = Vector3.one * .00625f;
        var key = MakeKey("Animated Key", glyph, sprite, controller);
        key.transform.SetParent(root.transform, false);
        return root;
    }

    public static string Verify()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Animation + "KeyPressLoop.anim");
        if (clip == null || !AnimationUtility.GetAnimationClipSettings(clip).loopTime)
            throw new InvalidOperationException("Missing looping clip.");
        var checks = new System.Collections.Generic.List<object>();
        foreach (string path in Directory.GetFiles(Prefabs, "*.prefab"))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var animator = prefab.GetComponentInChildren<Animator>(true);
            var label = prefab.GetComponentInChildren<UnityEngine.UI.Text>(true);
            var image = prefab.GetComponentInChildren<UnityEngine.UI.Image>(true);
            if (animator == null || animator.runtimeAnimatorController == null || label == null || label.font == null
                || image == null || image.sprite == null || image.raycastTarget || label.raycastTarget)
                throw new InvalidOperationException("Invalid key hint: " + path);
            checks.Add(new { path, glyph = label.text, fontSize = label.fontSize,
                unscaledTime = animator.updateMode == AnimatorUpdateMode.UnscaledTime });
        }
        var report = new { passed = true, clipLength = clip.length, loop = true, prefabs = checks,
            scene = SceneManager.GetActiveScene().path, playing = EditorApplication.isPlaying };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented);
        Directory.CreateDirectory("verification/key-press-hints");
        File.WriteAllText("verification/key-press-hints/prefab-verification.json", json);
        return json;
    }

    public static string RenderPreview()
    {
        var previousScene = SceneManager.GetActiveScene();
        var preview = EditorSceneManager.NewPreviewScene();
        var output = Path.GetFullPath("verification/key-press-hints");
        Directory.CreateDirectory(output);
        RenderTexture target = null;
        Texture2D pixels = null;
        Camera previewCamera = null;
        try
        {
            var cameraObject = new GameObject("Preview Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, preview);
            var camera = cameraObject.GetComponent<Camera>();
            previewCamera = camera;
            camera.scene = preview;
            camera.orthographic = true;
            camera.orthographicSize = 1.15f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.075f, .075f, .16f, 0f);
            camera.allowHDR = false;
            camera.allowMSAA = false;
            var names = new[] { "Left", "Right", "Jump", "Drink", "Skill", "Sober", "Restart" };
            var keys = new GameObject[names.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Key Hint " + names[i] + ".prefab"), preview);
                keys[i].transform.position = new Vector3((i - 3) * 1.03f, 0f, 0f);
                keys[i].GetComponent<Canvas>().worldCamera = camera;
            }
            VerifyPlayback(keys[3].GetComponentInChildren<Animator>());
            target = new RenderTexture(1400, 400, 24, RenderTextureFormat.ARGB32);
            target.Create();
            camera.targetTexture = target;
            pixels = new Texture2D(1400, 400, TextureFormat.RGBA32, false);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Animation + "KeyPressLoop.anim");
            for (int frame = 0; frame < 4; frame++)
            {
                foreach (var key in keys)
                {
                    var animator = key.GetComponentInChildren<Animator>();
                    clip.SampleAnimation(animator.gameObject, Times[frame]);
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                var previousTarget = RenderTexture.active;
                try
                {
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, 1400, 400), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(output, "preview-" + frame + ".png"), pixels.EncodeToPNG());
                }
                finally { RenderTexture.active = previousTarget; }
            }
            return "Rendered 4 labeled key-press frames; " + Verify();
        }
        finally
        {
            if (previewCamera != null) previewCamera.targetTexture = null;
            if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
            if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
            EditorSceneManager.ClosePreviewScene(preview);
            if (previousScene.IsValid() && previousScene.isLoaded) SceneManager.SetActiveScene(previousScene);
        }
    }

    private static void VerifyPlayback(Animator animator)
    {
        animator.Rebind();
        animator.Update(0f);
        var image = animator.transform.Find("Keycap").GetComponent<UnityEngine.UI.Image>();
        var glyph = (RectTransform)animator.transform.Find("Glyph");
        var expected = new[] { 1, 2, 3, 4, 1, 2, 3, 4 };
        var absoluteTimes = new[] { .05f, .35f, .45f, .70f, .86f, 1.16f, 1.26f, 1.51f };
        var samples = new System.Collections.Generic.List<object>();
        float previousTime = 0f;
        for (int i = 0; i < absoluteTimes.Length; i++)
        {
            animator.Update(absoluteTimes[i] - previousTime);
            previousTime = absoluteTimes[i];
            string expectedName = "key-press-" + expected[i];
            if (image.sprite.name != expectedName || Mathf.Abs(glyph.anchoredPosition.y - GlyphY[expected[i] - 1]) > .01f)
                throw new InvalidOperationException("Playback mismatch at " + previousTime + ": " + image.sprite.name
                    + " / glyph " + glyph.anchoredPosition.y + " expected " + expectedName);
            samples.Add(new { time = previousTime, sprite = image.sprite.name, glyphY = glyph.anchoredPosition.y });
        }
        File.WriteAllText("verification/key-press-hints/playback-verification.json",
            Newtonsoft.Json.JsonConvert.SerializeObject(new { passed = true, loopCount = 2, samples }, Newtonsoft.Json.Formatting.Indented));
    }
}
