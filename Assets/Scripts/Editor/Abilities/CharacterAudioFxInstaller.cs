using System;
using System.IO;
using System.Linq;
using System.Reflection;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody.Editor
{
    public static class CharacterAudioFxInstaller
    {
        public const string ProfilePath = WebAbilityInstaller.Root + "/DefaultAbilityFx.asset";
        public const string SourcePath = AbilityPrefabBuilder.Root + "/FX_PlayerAudio.prefab";
        public const string MixerPath = WebAbilityInstaller.Root + "/PlayerSfx.mixer";
        public const string IntroPrefabPath = "Assets/Prefabs/OMDB_InteractiveIntro.prefab";
        private const string ClipsRoot = "Assets/Audio/Day3/Sfx";

        [MenuItem("Over My Dead Body/Abilities/Install Shared Player Audio FX")]
        public static string Install()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Install audio FX outside Play Mode.");
            var profile = AssetDatabase.LoadAssetAtPath<AbilityFxProfile>(ProfilePath);
            if (profile == null) throw new InvalidOperationException("Install the shared ability FX profile first.");
            var so = new SerializedObject(profile);
            var output = so.FindProperty("soundOutput");
            if (output.objectReferenceValue == null) output.objectReferenceValue = EnsureMixer();
            EnsureSound(so, AbilityFxCues.Jump, "jump", -6f);
            EnsureSound(so, AbilityFxCues.AirJump, "jump", -6f);
            EnsureSound(so, AbilityFxCues.Land, "land", -10f);
            EnsureSound(so, AbilityFxCues.Fart, "fart", -6f);
            EnsureSound(so, AbilityFxCues.Lift, "lift", -7f);
            EnsureSound(so, AbilityFxCues.Throw, "throw", -6f);
            EnsureSound(so, AbilityFxCues.Charge, "knock", -6f);
            EnsureSound(so, AbilityFxCues.Ascend, "bigfart", -6f);
            EnsureSound(so, AbilityFxCues.Impact, "break", -7f);
            EnsureSound(so, AbilityFxCues.BodyLeave, "warp", -6f);
            EnsureSound(so, AbilityFxCues.BodyRecall, "recall", -6f);
            EnsureSound(so, AbilityFxCues.Death, "die", -3f);
            var teleport = FindStyle(so, AbilityFxCues.Teleport, out bool created);
            if (created)
            {
                var impact = profile.Find(AbilityFxCues.Impact);
                teleport.FindPropertyRelative("color").colorValue = impact.color;
                teleport.FindPropertyRelative("particles").intValue = impact.particles;
                teleport.FindPropertyRelative("speed").floatValue = impact.speed;
                teleport.FindPropertyRelative("size").floatValue = impact.size;
                teleport.FindPropertyRelative("lifetime").floatValue = impact.lifetime;
                teleport.FindPropertyRelative("ringRadius").floatValue = impact.ringRadius;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(profile);
            AudioSource source = EnsureSource(profile.SoundOutput);
            foreach (string path in new[] { AbilityPrefabBuilder.RunnerPath, IntroPrefabPath })
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    AttachTo(root, profile, source);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            return "Shared player audio FX installed on Runner and opening character; jump, fart, skills and death use the common profile and PlayerSfx mixer.";
        }

        public static void AttachTo(GameObject root)
        {
            var profile = AssetDatabase.LoadAssetAtPath<AbilityFxProfile>(ProfilePath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            if (profile != null && prefab != null) AttachTo(root, profile, prefab.GetComponent<AudioSource>());
        }

        private static void AttachTo(GameObject root, AbilityFxProfile profile, AudioSource source)
        {
            var audio = root.GetComponent<CharacterAudioFx>() ?? root.AddComponent<CharacterAudioFx>();
            var audioSo = new SerializedObject(audio);
            if (audioSo.FindProperty("profile").objectReferenceValue == null) audioSo.FindProperty("profile").objectReferenceValue = profile;
            if (audioSo.FindProperty("sourcePrefab").objectReferenceValue == null) audioSo.FindProperty("sourcePrefab").objectReferenceValue = source;
            audioSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AudioMixerGroup EnsureMixer()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                // The Editor provides no public asset-creation API for an AudioMixer.
                var type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");
                var create = type?.GetMethod("CreateMixerControllerAtPath", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (create == null) throw new InvalidOperationException("This Editor cannot create the PlayerSfx mixer.");
                mixer = create.Invoke(null, new object[] { MixerPath }) as AudioMixer;
            }
            if (mixer == null) throw new InvalidOperationException("PlayerSfx mixer creation failed.");
            return mixer.FindMatchingGroups("Master").Single();
        }

        private static void EnsureSound(SerializedObject so, string cue, string prefix, float gain)
        {
            var style = FindStyle(so, cue, out _);
            var clips = style.FindPropertyRelative("soundClips");
            if (clips.arraySize > 0) return; // Preserve authored replacements and tuning.
            var variants = AssetDatabase.FindAssets("t:AudioClip", new[] { ClipsRoot })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(clip => clip.name.StartsWith(prefix + "-", StringComparison.Ordinal)).ToArray();
            if (variants.Length == 0) throw new InvalidOperationException("No existing sound clips for " + cue);
            clips.arraySize = variants.Length;
            for (int i = 0; i < variants.Length; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = variants[i];
            style.FindPropertyRelative("soundGainDb").floatValue = gain;
        }

        private static SerializedProperty FindStyle(SerializedObject so, string cue, out bool created)
        {
            var styles = so.FindProperty("styles");
            for (int i = 0; i < styles.arraySize; i++)
            {
                var style = styles.GetArrayElementAtIndex(i);
                if (style.FindPropertyRelative("cue").stringValue == cue) { created = false; return style; }
            }
            int index = styles.arraySize;
            styles.arraySize = index + 1;
            var added = styles.GetArrayElementAtIndex(index);
            added.FindPropertyRelative("cue").stringValue = cue;
            added.FindPropertyRelative("color").colorValue = Color.white;
            added.FindPropertyRelative("particles").intValue = 0;
            foreach (string field in new[] { "speed", "directionBias", "ringRadius", "flowSeconds", "flowRate", "trailSeconds", "afterimageSeconds" })
                added.FindPropertyRelative(field).floatValue = 0f;
            added.FindPropertyRelative("lifetime").floatValue = 0.4f;
            added.FindPropertyRelative("size").floatValue = 0.16f;
            added.FindPropertyRelative("soundClips").arraySize = 0;
            added.FindPropertyRelative("soundGainDb").floatValue = -6f;
            created = true;
            return added;
        }

        private static AudioSource EnsureSource(AudioMixerGroup output)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            if (existing != null) return existing.GetComponent<AudioSource>() ?? throw new InvalidOperationException("Audio FX prefab has no AudioSource.");
            Directory.CreateDirectory(AbilityPrefabBuilder.Root);
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var source = new GameObject("FX_PlayerAudio", typeof(AudioSource)).GetComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.priority = 128;
                source.outputAudioMixerGroup = output;
                PrefabUtility.SaveAsPrefabAsset(source.gameObject, SourcePath);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath).GetComponent<AudioSource>();
        }
    }
}
