using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class IntegrateD1JumpHints
{
    private const string Output = "verification/key-press-hints/d1-stage-integration";
    private static string HierarchyPath(Transform t) => t.parent == null ? t.name : HierarchyPath(t.parent) + "/" + t.name;
    public static string Inspect()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Day1.unity" || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("D1 must be open outside Play mode.");
        Directory.CreateDirectory(Output);
        string snapshot = Output + "/Day1-live-before.unity";
        if (!File.Exists(snapshot) && !EditorSceneManager.SaveScene(scene, snapshot, true))
            throw new InvalidOperationException("Could not preserve the current unsaved scene.");
        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
        var report = new {
            scene = scene.path, dirty = scene.isDirty,
            hierarchy = all.Where(t => HierarchyPath(t).Count(c => c == '/') < 3).Select(t => new {
                path = HierarchyPath(t), active = t.gameObject.activeSelf,
                prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject),
                position = new[] { t.position.x, t.position.y, t.position.z },
                children = t.childCount
            }).ToArray(),
            hints = all.Select(t => t.GetComponent<Canvas>()).Where(c => c != null &&
                c.GetComponentsInChildren<Animator>(true).Any(a => a.runtimeAnimatorController != null &&
                    a.runtimeAnimatorController.name == "KeyPressLoop")).Select(c => new {
                path = HierarchyPath(c.transform),
                text = c.GetComponentInChildren<UnityEngine.UI.Text>(true).text,
                font = AssetDatabase.GetAssetPath(c.GetComponentInChildren<UnityEngine.UI.Text>(true).font),
                fontSize = c.GetComponentInChildren<UnityEngine.UI.Text>(true).fontSize
            }).ToArray(),
            fonts = all.Select(t => t.GetComponent<UnityEngine.UI.Text>()).Where(t => t != null).Select(t => new {
                path = HierarchyPath(t.transform), text = t.text, font = AssetDatabase.GetAssetPath(t.font)
            }).ToArray()
        };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented);
        File.WriteAllText(Output + "/before.json", json);
        return json;
    }
private const string AssemblyPath = "Assets/Prefabs/StageOne/Assemblies/Night Office.prefab";
    private const string HintGroupPath = "Assets/Prefabs/StageOne/Presentation/Office Jump Hints.prefab";
    private const string JumpPath = "Assets/Prefabs/Presentation/KeyHints/Key Hint Jump.prefab";
    private const string FontPath = "Assets/Fonts/Naikai/NaikaiFont-Regular.ttf";

    public static string Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Day1.unity" || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("D1 must be open outside Play mode.");
        Directory.CreateDirectory(Output);
        if (!File.Exists(Output + "/Day1-live-before.unity"))
            throw new InvalidOperationException("Run Inspect first to preserve unsaved edits.");
        if (!File.Exists(Output + "/Night Office-before.prefab"))
            File.Copy(AssemblyPath, Output + "/Night Office-before.prefab");
        var stage = scene.GetRootGameObjects().Single(g => g.name == "01 - Night Office");
        var existingMap = CaptureMap(stage.transform);
        File.WriteAllText(Output + "/map-before.json", Newtonsoft.Json.JsonConvert.SerializeObject(existingMap, Newtonsoft.Json.Formatting.Indented));
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        var jump = AssetDatabase.LoadAssetAtPath<GameObject>(JumpPath);
        if (font == null || jump == null) throw new InvalidOperationException("Missing project font or jump prefab.");

        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("Jump Hints");
            SceneManager.MoveGameObjectToScene(root, preview);
            var positions = new[] {
                new Vector3(4.47f, 4.50f, 0f), new Vector3(8.48f, 4.58f, 0f),
                new Vector3(12.45f, 4.70f, 0f), new Vector3(16.66f, 4.43f, 0f)
            };
            for (int i = 0; i < positions.Length; i++)
            {
                var hint = (GameObject)PrefabUtility.InstantiatePrefab(jump, preview);
                hint.name = "Jump Hint " + (i + 1).ToString("00");
                hint.transform.SetParent(root.transform, false);
                hint.transform.localPosition = positions[i];
                hint.transform.localScale = Vector3.one * .008f;
                var text = hint.GetComponentInChildren<UnityEngine.UI.Text>(true);
                text.font = font;
                text.fontSize = 25;
                text.text = "Space";
                PrefabUtility.RecordPrefabInstancePropertyModifications(hint);
                PrefabUtility.RecordPrefabInstancePropertyModifications(hint.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(text);
            }
            PrefabUtility.SaveAsPrefabAsset(root, HintGroupPath, out bool saved);
            if (!saved) throw new InvalidOperationException("Could not save Office Jump Hints.");
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }

        var contents = PrefabUtility.LoadPrefabContents(AssemblyPath);
        try
        {
            if (contents.transform.Find("Jump Hints") == null)
            {
                var group = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(HintGroupPath), contents.scene);
                group.name = "Jump Hints";
                group.transform.SetParent(contents.transform, false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(group);
                PrefabUtility.RecordPrefabInstancePropertyModifications(group.transform);
            }
            PrefabUtility.SaveAsPrefabAsset(contents, AssemblyPath, out bool saved);
            if (!saved) throw new InvalidOperationException("Could not update the stage assembly.");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }

        AssetDatabase.SaveAssets();
        stage = scene.GetRootGameObjects().Single(g => g.name == "01 - Night Office");
        var afterMap = CaptureMap(stage.transform);
        var changed = existingMap.Where(pair => !afterMap.ContainsKey(pair.Key) || afterMap[pair.Key] != pair.Value)
            .Select(pair => pair.Key).ToArray();
        if (changed.Length != 0) throw new InvalidOperationException("Existing map changed: " + string.Join(", ", changed));
        File.WriteAllText(Output + "/map-after.json", Newtonsoft.Json.JsonConvert.SerializeObject(afterMap, Newtonsoft.Json.Formatting.Indented));
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save D1.");
        return Verify();
    }

    private static System.Collections.Generic.SortedDictionary<string, string> CaptureMap(Transform root)
    {
        var result = new System.Collections.Generic.SortedDictionary<string, string>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (HierarchyPath(t).Contains("/Jump Hints")) continue;
            string key = HierarchyPath(t);
            result[key + "/placement"] = JsonUtility.ToJson(new Placement {
                localPosition = t.localPosition, localRotation = t.localRotation,
                localScale = t.localScale, worldPosition = t.position, active = t.gameObject.activeSelf
            });
            foreach (var c in t.GetComponents<Component>().Where(c => c != null && !(c is Transform)))
            {
                string value = EditorJsonUtility.ToJson(c);
                // Source IDs may be remapped during a prefab import; the public serialized
                // gameplay fields, geometry and placements remain the map contract.
                result[key + "/" + c.GetType().FullName] = value;
            }
        }
        return result;
    }

    [Serializable]
    private sealed class Placement
    {
        public Vector3 localPosition, localScale, worldPosition;
        public Quaternion localRotation;
        public bool active;
    }

    public static string Verify()
    {
        var scene = SceneManager.GetActiveScene();
        var stage = scene.GetRootGameObjects().Single(g => g.name == "01 - Night Office");
        var group = stage.transform.Find("Jump Hints");
        if (group == null || group.childCount != 4) throw new InvalidOperationException("Missing four stage jump hints.");
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        var checks = new System.Collections.Generic.List<object>();
        foreach (Transform hint in group)
        {
            var text = hint.GetComponentInChildren<UnityEngine.UI.Text>();
            var animator = hint.GetComponentInChildren<Animator>();
            var image = hint.GetComponentInChildren<UnityEngine.UI.Image>();
            if (text == null || text.font != font || text.text != "Space" || animator == null
                || animator.runtimeAnimatorController == null)
                throw new InvalidOperationException("Invalid hint " + hint.name);
            animator.Rebind();
            animator.Update(0f);
            animator.Update(.45f);
            if (image.sprite.name != "key-press-3") throw new InvalidOperationException("Key does not press.");
            animator.Update(.40f);
            if (image.sprite.name != "key-press-1") throw new InvalidOperationException("Key does not loop.");
            animator.Rebind();
            animator.Update(0f);
            checks.Add(new {
                path = HierarchyPath(hint), glyph = text.text, font = AssetDatabase.GetAssetPath(text.font),
                fontSize = text.fontSize, position = new[] { hint.position.x, hint.position.y, hint.position.z },
                linkedPrefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hint.gameObject),
                pressAndLoop = true
            });
        }
        EditorSceneManager.SaveScene(scene);
        var camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()).Single();
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/KeyHints/KeyPressLoop.anim");
        var phases = new[] { 0f, .35f, .45f, .70f };
        for (int i = 0; i < phases.Length; i++)
        {
            foreach (Transform hint in group) clip.SampleAnimation(hint.GetComponentInChildren<Animator>().gameObject, phases[i]);
            Capture(camera, Output + "/phase-" + i + ".png");
        }
        foreach (Transform hint in group) clip.SampleAnimation(hint.GetComponentInChildren<Animator>().gameObject, 0f);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = group.gameObject;
        var report = new {
            passed = true, saved = !scene.isDirty, scene = scene.path, group = HierarchyPath(group),
            stagePrefab = AssemblyPath, hintGroupPrefab = HintGroupPath, font = FontPath,
            mapUnchanged = File.ReadAllText(Output + "/map-before.json") == File.ReadAllText(Output + "/map-after.json"),
            hints = checks, playing = EditorApplication.isPlaying
        };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented);
        File.WriteAllText(Output + "/verification.json", json);
        return json;
    }

    private static void Capture(Camera camera, string filename)
    {
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
        try
        {
            target.Create();
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0f, 0f, 1280f, 720f), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(filename, pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(pixels);
        }
    }
}
