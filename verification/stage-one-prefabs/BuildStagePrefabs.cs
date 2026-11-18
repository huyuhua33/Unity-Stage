using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildStagePrefabs
{
    private const string ScenePath = "Assets/Scenes/StageOne.unity";
    private const string Folder = "Assets/Prefabs/StageOne/";
    private const string Output = "verification/stage-one-prefabs/";
    private static readonly List<string> Created = new List<string>();

    private sealed class Reference
    {
        public Component owner;
        public string property;
        public UnityEngine.Object target;
    }

    private static GameObject[] SceneObjects() => SceneManager.GetActiveScene().GetRootGameObjects()
        .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    private static bool Ignore(string path) => path == "m_ObjectHideFlags" || path.StartsWith("m_CorrespondingSourceObject") ||
        path.StartsWith("m_PrefabInstance") || path.StartsWith("m_PrefabAsset") || IsPointerToken(path);
    // Unity changes these storage IDs when the saved scene is reloaded. Compare
    // object references by their logical scene path or asset GUID instead.
    private static bool IsPointerToken(string path) => path.EndsWith(".m_FileID") || path.EndsWith(".m_PathID");
    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string ObjectKey(UnityEngine.Object value)
    {
        if (value == null) return "null";
        if (EditorUtility.IsPersistent(value))
        {
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out string guid, out long id)) return "asset:" + guid + ":" + id;
            return "asset:" + AssetDatabase.GetAssetPath(value) + ":" + value.name;
        }
        if (value is GameObject go) return "scene:" + PathOf(go.transform);
        if (value is Component c)
        {
            int index = Array.IndexOf(c.gameObject.GetComponents(c.GetType()), c);
            return "scene:" + PathOf(c.transform) + ":" + c.GetType().FullName + ":" + index;
        }
        return value.GetType().FullName + ":" + value.name;
    }

    private static string Value(SerializedProperty p)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.ObjectReference: return ObjectKey(p.objectReferenceValue);
            case SerializedPropertyType.Integer: return p.longValue.ToString(CultureInfo.InvariantCulture);
            case SerializedPropertyType.Boolean: return p.boolValue.ToString();
            case SerializedPropertyType.Float: return Number(p.doubleValue);
            case SerializedPropertyType.String: return p.stringValue;
            case SerializedPropertyType.Enum: return p.intValue.ToString();
            case SerializedPropertyType.ArraySize: return p.intValue.ToString();
            case SerializedPropertyType.LayerMask: return p.intValue.ToString();
            case SerializedPropertyType.Color: return JsonUtility.ToJson(p.colorValue);
            case SerializedPropertyType.Vector2: return JsonUtility.ToJson(p.vector2Value);
            case SerializedPropertyType.Vector3: return JsonUtility.ToJson(p.vector3Value);
            case SerializedPropertyType.Vector4: return JsonUtility.ToJson(p.vector4Value);
            case SerializedPropertyType.Quaternion: return JsonUtility.ToJson(p.quaternionValue);
            case SerializedPropertyType.Rect: return JsonUtility.ToJson(p.rectValue);
            case SerializedPropertyType.Bounds: return JsonUtility.ToJson(p.boundsValue);
            case SerializedPropertyType.Vector2Int: return JsonUtility.ToJson(p.vector2IntValue);
            case SerializedPropertyType.Vector3Int: return JsonUtility.ToJson(p.vector3IntValue);
            case SerializedPropertyType.AnimationCurve:
                return string.Join(";", p.animationCurveValue.keys.Select(k => Number(k.time) + "," + Number(k.value) + "," + Number(k.inTangent) + "," + Number(k.outTangent)));
            default: return null;
        }
    }

    public static SortedDictionary<string, string> Snapshot()
    {
        var result = new SortedDictionary<string, string>();
        foreach (var go in SceneObjects())
        {
            var targets = new List<UnityEngine.Object> { go };
            targets.AddRange(go.GetComponents<Component>().Where(c => c != null));
            foreach (var target in targets)
            {
                string key = ObjectKey(target);
                var property = new SerializedObject(target).GetIterator();
                while (property.Next(true))
                {
                    if (Ignore(property.propertyPath)) continue;
                    string value = Value(property);
                    if (value != null) result[key + "/" + property.propertyPath] = value;
                }
            }
        }
        return result;
    }

    private static List<Reference> CaptureReferences()
    {
        var result = new List<Reference>();
        foreach (var owner in SceneObjects().SelectMany(g => g.GetComponents<Component>()).Where(c => c != null))
        {
            var p = new SerializedObject(owner).GetIterator();
            while (p.Next(true))
            {
                if (Ignore(p.propertyPath) || p.propertyPath == "m_GameObject" || p.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (p.objectReferenceValue == null || EditorUtility.IsPersistent(p.objectReferenceValue)) continue;
                result.Add(new Reference { owner = owner, property = p.propertyPath, target = p.objectReferenceValue });
            }
        }
        return result;
    }

    private static void RestoreReferences(IEnumerable<Reference> references)
    {
        foreach (var group in references.GroupBy(r => r.owner))
        {
            var settings = new SerializedObject(group.Key);
            bool changed = false;
            foreach (var r in group)
            {
                var p = settings.FindProperty(r.property);
                if (p == null) throw new InvalidOperationException("A serialized scene field disappeared: " + r.property);
                if (p.objectReferenceValue == r.target) continue;
                p.objectReferenceValue = r.target;
                changed = true;
            }
            if (changed) settings.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.IsPartOfPrefabInstance(group.Key)) PrefabUtility.RecordPrefabInstancePropertyModifications(group.Key);
        }
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    private static void Connect(GameObject go, string relativePath)
    {
        if (PrefabUtility.IsAnyPrefabInstanceRoot(go)) return;
        string path = Folder + relativePath + ".prefab";
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        string originalName = go.name;
        Vector3 position = go.transform.localPosition;
        Quaternion rotation = go.transform.localRotation;
        Vector3 scale = go.transform.localScale;
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, path, InteractionMode.AutomatedAction, out bool success);
            if (!success) throw new InvalidOperationException("Could not create " + path);
            Created.Add(path);
            // A reusable prefab starts at its own origin. Placement remains an
            // instance override, and authored rotation/scale remain its defaults.
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                contents.name = Path.GetFileNameWithoutExtension(path);
                contents.transform.localPosition = Vector3.zero;
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }
        else
        {
            var settings = new ConvertToPrefabInstanceSettings
            {
                objectMatchMode = ObjectMatchMode.ByHierarchy,
                recordPropertyOverridesOfMatches = true,
                componentsNotMatchedBecomesOverride = true,
                gameObjectsNotMatchedBecomesOverride = true,
                changeRootNameToAssetName = false,
                logInfo = false
            };
            PrefabUtility.ConvertToPrefabInstance(go, asset, settings, InteractionMode.AutomatedAction);
        }
        go.name = originalName;
        go.transform.localPosition = position;
        go.transform.localRotation = rotation;
        go.transform.localScale = scale;
        PrefabUtility.RecordPrefabInstancePropertyModifications(go);
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
    }

    public static string Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ScenePath || scene.isDirty)
            throw new InvalidOperationException("Open the saved StageOne scene outside Play mode before converting objects.");
        Directory.CreateDirectory(Output + "before");
        if (!File.Exists(Output + "before/StageOne.unity")) File.Copy(ScenePath, Output + "before/StageOne.unity");
        var before = Snapshot();
        File.WriteAllText(Output + "before-state.json", JsonConvert.SerializeObject(before, Formatting.Indented));
        var references = CaptureReferences();
        Created.Clear();
        var root = GameObject.Find("01 - Night Office").transform;

        var glass = root.Find("Gameplay Objects/Broken Glass");
        foreach (Transform item in glass)
        {
            float width = item.GetComponent<SpriteRenderer>().sprite.rect.width;
            Connect(item.gameObject, "Hazards/Broken Glass " + Mathf.RoundToInt(width));
        }
        Connect(root.Find("Gameplay Objects/Rolling Swivel Chair").gameObject, "Props/Rolling Swivel Chair");
        Connect(root.Find("Gameplay Objects/Breakaway Vent").gameObject, "Props/Breakaway Vent");
        foreach (Transform lamp in root.Find("Gameplay Objects/Falling Tube Lights"))
            Connect(lamp.gameObject, "Hazards/Falling Tube Light");
        foreach (Transform section in root.Find("Terrain Sections (40 px Grid)"))
            Connect(section.gameObject, "Terrain/" + section.name);
        Connect(root.Find("Backgrounds").gameObject, "Presentation/Office Backgrounds");
        foreach (Transform zone in root.Find("Stage Flow"))
        {
            if (zone.name.EndsWith("Checkpoint")) Connect(zone.gameObject, "Flow/Checkpoint");
            else if (zone.name == "Elevator Exit") Connect(zone.gameObject, "Flow/Elevator Exit");
        }
        // Restore cross-object wiring before the assembly captures nested Prefab
        // overrides (vent -> duct, tubes -> light regions, and Runner reset events).
        RestoreReferences(references);
        Connect(root.gameObject, "Assemblies/Night Office");
        Connect(GameObject.Find("Stage HUD"), "Presentation/Stage HUD");
        Connect(GameObject.Find("Main Camera"), "Presentation/Stage Camera");
        RestoreReferences(references);

        var after = Snapshot();
        var changes = before.Keys.Union(after.Keys).Where(k => !before.ContainsKey(k) || !after.ContainsKey(k) || before[k] != after[k])
            .Select(k => k + "\n  before=" + (before.ContainsKey(k) ? before[k] : "<absent>") + "\n  after=" + (after.ContainsKey(k) ? after[k] : "<absent>")).ToArray();
        File.WriteAllText(Output + "after-state.json", JsonConvert.SerializeObject(after, Formatting.Indented));
        File.WriteAllLines(Output + "conversion-differences.txt", changes);
        File.WriteAllLines(Output + "created-prefabs.txt", Created);
        if (changes.Length != 0) throw new InvalidOperationException("Prefab conversion changed " + changes.Length + " authored values.\n" + string.Join("\n", changes.Take(15)));
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return Audit();
    }

    public static string Audit()
    {
        var errors = new List<string>();
        var objects = SceneObjects();
        var report = new List<string>();
        foreach (var go in objects)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(go)) errors.Add("Not a Prefab instance: " + PathOf(go.transform));
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0) errors.Add("Missing script: " + PathOf(go.transform));
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go)) report.Add(PathOf(go.transform) + " -> " + PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go));
            foreach (var c in go.GetComponents<Component>().Where(c => c != null))
            {
                var p = new SerializedObject(c).GetIterator();
                while (p.Next(true))
                    if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && p.objectReferenceEntityIdValue != default)
                        errors.Add("Missing reference: " + PathOf(go.transform) + "." + p.propertyPath);
            }
        }
        var baseline = JsonConvert.DeserializeObject<SortedDictionary<string, string>>(File.ReadAllText(Output + "before-state.json"))
            .Where(pair => !IsPointerToken(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        var current = Snapshot();
        var changes = baseline.Keys.Union(current.Keys).Where(k => !baseline.ContainsKey(k) || !current.ContainsKey(k) || baseline[k] != current[k]).ToArray();
        if (changes.Length != 0) errors.Add("Authored property changes: " + string.Join(", ", changes.Take(8)));
        File.WriteAllLines(Output + "scene-prefab-instances.txt", report);
        if (errors.Count != 0) throw new InvalidOperationException(string.Join("\n", errors));
        string result = $"PASS: All {objects.Length} scene GameObjects belong to Prefab instances; {report.Count} connected instance roots; {current.Count} authored property values unchanged; no missing scripts or references.";
        File.WriteAllText(Output + "prefab-audit.txt", result);
        return result;
    }

    public static string AuditAssets()
    {
        var errors = new List<string>();
        var paths = File.ReadAllLines(Output + "created-prefabs.txt");
        foreach (string path in paths)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { errors.Add("Cannot load " + path); continue; }
            if (asset.transform.localPosition != Vector3.zero) errors.Add("Prefab origin is not zero: " + path);
            foreach (var t in asset.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) errors.Add("Missing script in " + path);
                foreach (var component in t.GetComponents<Component>().Where(c => c != null))
                {
                    var property = new SerializedObject(component).GetIterator();
                    while (property.Next(true))
                        if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null && property.objectReferenceEntityIdValue != default)
                            errors.Add("Missing reference in " + path + ": " + property.propertyPath);
                }
            }
        }
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
        string result = $"PASS: All {paths.Length} new Prefab assets load, use local origin zero, and have no missing scripts or references.";
        File.WriteAllText(Output + "asset-audit.txt", result);
        return result;
    }
}
