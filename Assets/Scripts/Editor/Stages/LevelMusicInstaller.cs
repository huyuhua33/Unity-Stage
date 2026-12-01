using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace OverMyDeadBody.Editor
{
    // A shared AudioSource prefab is enough: each scene owns its music and unloads it normally.
    public static class LevelMusicInstaller
    {
        public const string ClipPath = "Assets/Audio/Music/bgm-b-sober.ogg";
        // B plays normally, A during story and dialogue; each has a drunk take for the drunk world.
        public const string NormalDrunkPath = "Assets/Audio/Music/bgm-b-drunk.ogg", StorySoberPath = "Assets/Audio/Day3/Music/bgm-sober.mp3", StoryDrunkPath = "Assets/Audio/Day3/Music/bgm-drunk.mp3";
        private const string OldClipPath = "Assets/Audio/Day1/BGM.mp3";
        public const string PrefabPath = "Assets/Prefabs/Presentation/Background Music.prefab";
        public static readonly string[] Scenes = { "Opening", "IntroDemo", "Day1", "Day2", "Day3", "Day4", "Day5", "JumpPractice", "SkillSandbox" };

        [MenuItem("Over My Dead Body/Audio/Apply Music To All Levels")]
        public static void FromMenu() => Debug.Log(Install());

        public static string Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode before applying music.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save unsaved scenes before applying music.");
            ConfigurePrefab();
            Scene original = SceneManager.GetActiveScene();
            try
            {
                foreach (string name in Scenes)
                {
                    string path = "Assets/Scenes/" + name + ".unity";
                    string backup = "verification/level-music/before/" + path;
                    Directory.CreateDirectory(Path.GetDirectoryName(backup));
                    if (!File.Exists(backup)) File.Copy(path, backup);
                    Scene scene = SceneManager.GetSceneByPath(path);
                    bool owned = !scene.isLoaded;
                    if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        EnsureScene(scene);
                        EditorSceneManager.MarkSceneDirty(scene);
                        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save music in " + path);
                    }
                    finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
                }
                AssetDatabase.SaveAssets();
                return "Applied shared B/A level music to " + string.Join(", ", Scenes) + "; disabled duplicate music sources and preserved sound effects.";
            }
            finally { if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original); }
        }

        public static GameObject EnsurePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null) return existing;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            if (clip == null) throw new FileNotFoundException("Background music is missing.", ClipPath);
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Presentation")) AssetDatabase.CreateFolder("Assets/Prefabs", "Presentation");
            Scene preview = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Background Music", typeof(AudioSource));
            SceneManager.MoveGameObjectToScene(root, preview);
            try
            {
                var source = root.GetComponent<AudioSource>();
                source.clip = clip;
                source.loop = true;
                source.playOnAwake = true;
                source.volume = 0.22f;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                source.priority = 16;
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(preview); }
        }

        [MenuItem("Over My Dead Body/Audio/Update Music Prefab")]
        public static void ConfigurePrefabFromMenu() => Debug.Log("Music prefab: " + ConfigurePrefab());

        // Sets the shared prefab to B, and adds the layer switcher with its four clips.
        public static string ConfigurePrefab()
        {
            EnsurePrefab();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var source = root.GetComponent<AudioSource>();
                source.clip = Load(ClipPath);
                if (!root.TryGetComponent<LevelMusic>(out var music)) music = root.AddComponent<LevelMusic>();
                var so = new SerializedObject(music);
                so.FindProperty("normalSober").objectReferenceValue = Load(ClipPath);
                so.FindProperty("normalDrunk").objectReferenceValue = Load(NormalDrunkPath);
                so.FindProperty("storySober").objectReferenceValue = Load(StorySoberPath);
                so.FindProperty("storyDrunk").objectReferenceValue = Load(StoryDrunkPath);
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return "B normal, A story, each with a drunk take";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static AudioClip Load(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path) ?? throw new FileNotFoundException("Music clip is missing.", path);

        public static bool IsMusic(AudioSource source)
        {
            string path = AssetDatabase.GetAssetPath(source.clip);
            return path == ClipPath || path == OldClipPath || path.StartsWith("Assets/Audio/Music/", StringComparison.Ordinal) || path.StartsWith("Assets/Audio/Day3/Music/", StringComparison.Ordinal);
        }

        public static void EnsureScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) throw new ArgumentException("Scene must be loaded.", nameof(scene));
            var roots = scene.GetRootGameObjects();
            var sources = roots.SelectMany(r => r.GetComponentsInChildren<AudioSource>(true)).ToArray();
            var shared = sources.FirstOrDefault(s => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(s.gameObject) == PrefabPath);
            if (shared == null)
                shared = ((GameObject)PrefabUtility.InstantiatePrefab(EnsurePrefab(), scene)).GetComponent<AudioSource>();
            foreach (var source in sources)
            {
                if (source == shared || !IsMusic(source)) continue;
                source.enabled = false;
                source.playOnAwake = false;
                EditorUtility.SetDirty(source);
                if (PrefabUtility.IsPartOfPrefabInstance(source)) PrefabUtility.RecordPrefabInstancePropertyModifications(source);
            }
            // IntroDemo previously had a camera without a listener.
            if (!roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Any(l => l.isActiveAndEnabled))
            {
                var cameras = roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).Where(c => c.isActiveAndEnabled).ToArray();
                Camera camera = cameras.FirstOrDefault(c => c.CompareTag("MainCamera")) ?? cameras.FirstOrDefault();
                if (camera == null) throw new InvalidOperationException("No active camera for audio in " + scene.name);
                if (!camera.TryGetComponent<AudioListener>(out var listener)) listener = camera.gameObject.AddComponent<AudioListener>();
                listener.enabled = true;
                EditorUtility.SetDirty(listener);
                if (PrefabUtility.IsPartOfPrefabInstance(listener)) PrefabUtility.RecordPrefabInstancePropertyModifications(listener);
            }
        }
    }
}
