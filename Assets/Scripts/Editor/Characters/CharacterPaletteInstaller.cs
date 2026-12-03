using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OverMyDeadBody.Editor
{
    // Jimmy's drunk palettes (Drive 主角/色違_藍綠, 色違_紫) and the drowning frames (主角/Drown, 2026-12-03).
    // Variants keep the normal file names, so frame i of a normal animation maps to the same file in each palette.
    public static class CharacterPaletteInstaller
    {
        private const string Art = "Assets/Art/Characters/Protagonist/";
        private static readonly string[] Families = { "Drink", "Electrocute", "Fall", "Fart", "GlassDeath", "Idle", "Jump", "Run", "Drown" };

        [MenuItem("Over My Dead Body/Character/Install Drunk Palettes")]
        public static void FromMenu() => Debug.Log(Install());

        public static string Install()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string folder in new[] { Art + "Drown", Art + "Variants/Teal", Art + "Variants/Purple" }) ImportArt(folder);

            var drown = CharacterHazardInstaller.BuildDrownClip();

            var normal = new List<Sprite>(); var teal = new List<Sprite>(); var purple = new List<Sprite>();
            foreach (string family in Families)
            foreach (string file in Directory.GetFiles(Art + family).Where(IsImage).OrderBy(f => f))
            {
                string name = Path.GetFileName(file);
                var n = AssetDatabase.LoadAssetAtPath<Sprite>(Art + family + "/" + name);
                var t = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Variants/Teal/" + family + "/" + name);
                var p = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Variants/Purple/" + family + "/" + name);
                if (n == null || t == null || p == null) { Debug.LogWarning($"Palette: missing {family}/{name}"); continue; }
                normal.Add(n); teal.Add(t); purple.Add(p);
            }

            var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Runner.prefab");
            try
            {
                var visual = root.GetComponentInChildren<RunnerAnimator>(true);
                var palette = visual.GetComponent<RunnerPalette>() ?? visual.gameObject.AddComponent<RunnerPalette>();
                var data = new SerializedObject(palette);
                data.FindProperty("character").objectReferenceValue = root.GetComponentInChildren<Abilities.CharacterAbilityController>(true);
                Fill(data.FindProperty("normal"), normal); Fill(data.FindProperty("teal"), teal); Fill(data.FindProperty("purple"), purple);
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/Runner.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            return $"Drunk palettes: {normal.Count} frames mapped (teal = 1 bottle, purple = 2). Drown clip {drown.length:F2}s.";
        }

        private static bool IsImage(string f) => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

        private static void Fill(SerializedProperty list, List<Sprite> sprites)
        {
            list.arraySize = sprites.Count;
            for (int i = 0; i < sprites.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        // Same import as the normal frames (CharacterHazardInstaller).
        private static void ImportArt(string folder)
        {
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(IsImage))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.maxTextureSize = 512;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }

    }
}
