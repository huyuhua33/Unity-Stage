using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace OverMyDeadBody.Editor
{
    public static class StageOneFeedbackUpdate
    {
        public const string ScenePath = "Assets/Scenes/StageOne.unity";
        public const string Output = "verification/stage-one-update-20261114";
        private const string Art = "Assets/Art/StageOne/";
        private const string Prefabs = "Assets/Prefabs/StageOne/";

        [MenuItem("Over My Dead Body/Stage One/Apply November Feedback")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before applying feedback.");
            Directory.CreateDirectory(Output);
            Backup(ScenePath);
            foreach (string prefab in new[] { "Carton", "Falling Stair", "Conveyor", "Moving Platform" })
                Backup(Prefabs + prefab + ".prefab");

            // Keep existing sprite IDs while expanding slices to the updated source dimensions.
            ImportFull(Art + "Background/中景開燈.png", true);
            ImportFull(Art + "Background/中景關燈.png");
            ImportFull(Art + "Objects/紙箱.png");
            ImportFull(Art + "Objects/紙箱2.png");
            ImportFull(Art + "Objects/移動平台.png");
            foreach (string file in Directory.GetFiles(Art + "Objects/Walkway", "*.png")) ImportFull(file);

            UpdatePrefab("Carton", root =>
            {
                ConfigureBreakaway(root.GetComponent<StageBreakaway>(), 0.18f, 0f, 12f, true);
                var visual = root.GetComponentInChildren<SpriteRenderer>();
                visual.sprite = SpriteAt(Art + "Objects/紙箱2.png");
                visual.transform.localScale = new Vector3(40f / 45f, 1f, 1f);
            });
            UpdatePrefab("Falling Stair", root => ConfigureBreakaway(root.GetComponent<StageBreakaway>(), 0.25f, 3f, 24f, false));
            UpdatePrefab("Conveyor", root =>
            {
                Set(root.GetComponent<PlatformSurface2D>(), "beltSpeed", -4.25f);
                Set(root.GetComponentInChildren<StageSpriteLoop>(), "framesPerSecond", 14f);
                // New artwork is eight pixels taller; keep its top on the authored contact surface.
                var visual = root.GetComponentInChildren<SpriteRenderer>();
                visual.transform.localPosition = new Vector3(0f, -8f / 64f, 0f);
            });
            UpdatePrefab("Moving Platform", root =>
            {
                var visual = root.GetComponentInChildren<SpriteRenderer>();
                visual.transform.localScale = new Vector3(120f / 123f, 40f / 42f, 1f);
            });

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (StageBreakaway obstacle in UnityEngine.Object.FindObjectsByType<StageBreakaway>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(obstacle.gameObject);
                if (path == Prefabs + "Carton.prefab") ConfigureBreakaway(obstacle, 0.18f, 0f, 12f, true);
                if (path == Prefabs + "Falling Stair.prefab") ConfigureBreakaway(obstacle, 0.25f, 3f, 24f, false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(obstacle);
            }

            var middle = GameObject.Find("Office Interior").GetComponent<SpriteRenderer>();
            middle.sprite = SpriteAt(Art + "Background/中景關燈.png");
            middle.transform.position = new Vector3(40f, 5.625f, 0f);
            ConfigureLamp("West Tube", new Vector2(44.875f, 3.546875f), middle, "West Light Region", new Rect(2768, 80, 224, 176));
            ConfigureLamp("East Tube", new Vector2(53f, 3.546875f), middle, "East Light Region", new Rect(3264, 80, 256, 176));
            var elevator = GameObject.Find("Elevator Tube").GetComponent<StageFallingLight>();
            Set(elevator, "warningSeconds", 0.8f);

            var chair = GameObject.Find("Rolling Swivel Chair").transform;
            chair.localScale = new Vector3(1.6f, 1.6f, 1f);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Stage One feedback applied: one-touch carton crumble, faster stair, independent light flicker, stronger belts, larger chair.");
        }

        public static void RunBatch()
        {
            try
            {
                Apply();
                SessionState.SetBool(StageOneFeedbackVerification.BatchKey, true);
                EditorApplication.isPlaying = true;
            }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/failure.txt", error.ToString());
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        private static void ConfigureLamp(string name, Vector2 position, SpriteRenderer middle, string regionName, Rect region)
        {
            var lamp = GameObject.Find(name).GetComponent<StageFallingLight>();
            float shiftY = position.y - lamp.transform.position.y;
            lamp.transform.position = position;
            var settings = new SerializedObject(lamp);
            settings.FindProperty("dropDistance").floatValue += shiftY;
            settings.FindProperty("warningSeconds").floatValue = 0.8f;
            var parent = middle.transform.parent;
            var existing = parent.Find(regionName);
            var patch = existing != null ? existing.GetComponent<SpriteRenderer>() : new GameObject(regionName).AddComponent<SpriteRenderer>();
            patch.transform.SetParent(parent, false);
            patch.transform.position = new Vector3(region.center.x / 64f, region.center.y / 64f, 0f);
            patch.sprite = SpriteAt(Art + "Background/中景開燈.png", regionName);
            patch.sharedMaterial = middle.sharedMaterial;
            patch.sortingLayerID = middle.sortingLayerID;
            patch.sortingOrder = middle.sortingOrder + 1;
            settings.FindProperty("backdropGlow").objectReferenceValue = patch;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ImportFull(string path, bool lightRegions = false)
        {
            Backup(path + ".meta");
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 64f;
            importer.maxTextureSize = 8192;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var rects = provider.GetSpriteRects().ToList();
            if (rects.Count == 0)
                rects.Add(new SpriteRect { name = Path.GetFileNameWithoutExtension(path) + "_0", spriteID = GUID.Generate() });
            rects[0].rect = new Rect(0, 0, width, height);
            rects[0].alignment = SpriteAlignment.Center;
            rects[0].pivot = Vector2.one * 0.5f;
            if (lightRegions)
            {
                AddRegion(rects, "West Light Region", new Rect(2768, 80, 224, 176));
                AddRegion(rects, "East Light Region", new Rect(3264, 80, 256, 176));
            }
            provider.SetSpriteRects(rects.ToArray());
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void AddRegion(List<SpriteRect> rects, string name, Rect region)
        {
            if (rects.Any(r => r.name == name)) return;
            rects.Add(new SpriteRect { name = name, rect = region, alignment = SpriteAlignment.Center,
                pivot = Vector2.one * 0.5f, spriteID = GUID.Generate() });
        }

        private static void UpdatePrefab(string name, Action<GameObject> update)
        {
            string path = Prefabs + name + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try { update(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        public static Sprite SpriteAt(string path, string name = null) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .First(s => name == null || s.name == name);

        private static void ConfigureBreakaway(StageBreakaway target, float warning, float restore, float fps, bool crumble)
        {
            var settings = new SerializedObject(target);
            settings.FindProperty("warningSeconds").floatValue = warning;
            settings.FindProperty("requireContinuousContact").boolValue = false;
            settings.FindProperty("restoreSeconds").floatValue = restore;
            settings.FindProperty("framesPerSecond").floatValue = fps;
            settings.FindProperty("crumbleIntoPieces").boolValue = crumble;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(UnityEngine.Object target, string field, float value)
        {
            var settings = new SerializedObject(target);
            settings.FindProperty(field).floatValue = value;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Backup(string path)
        {
            if (!File.Exists(path)) return;
            string target = Output + "/before/" + path;
            if (File.Exists(target)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(path, target);
        }
    }
}
