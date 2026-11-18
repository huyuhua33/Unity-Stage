using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlaceD1JumpHints
{
    private const string ScenePath = "Assets/Scenes/Day1.unity";
    private const string Output = "verification/key-press-hints/d1";
    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    public static string Inspect()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Place map hints outside Play mode.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Unsaved scene: " + SceneManager.GetSceneAt(i).path);
        Directory.CreateDirectory(Output);
        string backup = Output + "/Day1-before.unity";
        if (!File.Exists(backup)) File.Copy(ScenePath, backup);
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
        var cubes = objects.Where(t => t.name == "Cube" || t.name.StartsWith("Cube ("))
            .OrderBy(t => t.position.x).ToArray();
        var report = new {
            scene = scene.path,
            dirty = scene.isDirty,
            roots = scene.GetRootGameObjects().Select(g => g.name).ToArray(),
            cubes = cubes.Select(t => new {
                path = PathOf(t),
                position = new [] { t.position.x, t.position.y, t.position.z },
                scale = new [] { t.lossyScale.x, t.lossyScale.y, t.lossyScale.z },
                components = t.GetComponents<Component>().Select(c => c == null ? "Missing" : c.GetType().Name).ToArray()
            }).ToArray(),
            cameras = objects.Select(t => t.GetComponent<Camera>()).Where(c => c != null).Select(c => new {
                path = PathOf(c.transform), size = c.orthographicSize,
                position = new [] { c.transform.position.x, c.transform.position.y, c.transform.position.z }
            }).ToArray()
        };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented);
        File.WriteAllText(Output + "/before.json", json);
        return json;
    }

    public static string Place()
    {
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Inspect and open D1 outside Play mode first.");
        var cubes = scene.GetRootGameObjects().Where(g => g.name == "Cube" || g.name.StartsWith("Cube ("))
            .OrderBy(g => g.transform.position.x).ToArray();
        if (cubes.Length != 4) throw new InvalidOperationException("Expected the four authored Cube markers.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Prefabs/Presentation/KeyHints/Key Hint Jump.prefab");
        if (prefab == null) throw new InvalidOperationException("Missing Space key hint prefab.");
        var camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).Single();
        Capture(camera, "before.png");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Place D1 Space jump hints at cube markers");
        var hints = new System.Collections.Generic.List<GameObject>();
        foreach (var cube in cubes)
        {
            var renderer = cube.GetComponent<MeshRenderer>();
            var collider = cube.GetComponent<BoxCollider>();
            Undo.RecordObjects(new UnityEngine.Object[] { renderer, collider }, "Hide cube placeholder");
            renderer.enabled = false;
            collider.enabled = false;
            var existing = cube.transform.Find("Jump Key Hint");
            GameObject hint;
            if (existing != null) hint = existing.gameObject;
            else
            {
                hint = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(hint, "Add looping Space hint");
                Undo.SetTransformParent(hint.transform, cube.transform, "Parent hint to cube marker");
            }
            Undo.RecordObject(hint.transform, "Align hint with cube marker");
            hint.name = "Jump Key Hint";
            hint.transform.localPosition = Vector3.zero;
            hint.transform.localRotation = Quaternion.identity;
            hint.transform.localScale = Vector3.one * .008f;
            var canvas = hint.GetComponent<Canvas>();
            Undo.RecordObject(canvas, "Bind map camera");
            canvas.worldCamera = camera;
            PrefabUtility.RecordPrefabInstancePropertyModifications(hint.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(canvas);
            hints.Add(hint);
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("D1 scene save failed.");

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/KeyHints/KeyPressLoop.anim");
        var phases = new[] { 0f, .35f, .45f, .70f };
        for (int i = 0; i < phases.Length; i++)
        {
            foreach (var hint in hints)
                clip.SampleAnimation(hint.GetComponentInChildren<Animator>().gameObject, phases[i]);
            Capture(camera, "phase-" + i + ".png");
        }
        foreach (var hint in hints) clip.SampleAnimation(hint.GetComponentInChildren<Animator>().gameObject, 0f);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = hints[0];
        var report = new {
            passed = true, scene = scene.path, saved = !scene.isDirty,
            hints = hints.Select(h => new {
                parent = h.transform.parent.name,
                position = new[] { h.transform.position.x, h.transform.position.y, h.transform.position.z },
                glyph = h.GetComponentInChildren<UnityEngine.UI.Text>().text,
                linkedPrefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(h),
                loop = AnimationUtility.GetAnimationClipSettings(clip).loopTime,
                cubeRendererHidden = !h.transform.parent.GetComponent<MeshRenderer>().enabled,
                cubeColliderDisabled = !h.transform.parent.GetComponent<BoxCollider>().enabled
            }).ToArray()
        };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented);
        File.WriteAllText(Output + "/placement-verification.json", json);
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
            File.WriteAllBytes(Output + "/" + filename, pixels.EncodeToPNG());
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
