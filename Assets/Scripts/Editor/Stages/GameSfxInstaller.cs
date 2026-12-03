using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace OverMyDeadBody.Editor
{
    // Builds Resources/Audio/GameSfxLibrary.asset. Clips are found by file name "<file>-<n>"; re-running keeps nothing by hand.
    public static class GameSfxInstaller
    {
        public const string LibraryAsset = "Assets/Resources/Audio/GameSfxLibrary.asset";
        private const string Mixer = "Assets/Settings/CharacterAbilities/PlayerSfx.mixer";
        private static readonly string[] Folders = { "Assets/Audio/Sfx", "Assets/Audio/Day3/Sfx" };

        // cue, file prefix, volume, pitch jitter, min interval, yield to
        private static readonly (string cue, string file, float volume, float jitter, float gap, string[] yieldTo)[] Table =
        {
            ("ui.move", "ui-move", .5f, .04f, .04f, null),
            ("ui.confirm", "ui-confirm", .7f, 0f, .05f, null),
            ("ui.back", "ui-back", .6f, 0f, .05f, null),
            ("ui.open", "ui-open", .6f, 0f, .1f, null),
            ("ui.close", "ui-close", .55f, 0f, .1f, null),
            ("talk", "talk", .35f, .12f, .05f, null),
            ("talk.next", "talk-next", .5f, .03f, .08f, null),
            ("room", "room", .5f, 0f, .3f, null),
            ("checkpoint", "checkpoint", .4f, .03f, .4f, new[] { "room", "respawn" }),
            ("respawn", "respawn", .45f, .03f, .2f, null),
            ("clear", "clear", .85f, 0f, 1f, null),
            ("step", "step", .35f, .08f, .12f, null),
            ("death.zap", "zap", .7f, .05f, .3f, null),
            ("death.glass", "shatter", .75f, .05f, .3f, null),
            ("death.fall", "fall", .6f, 0f, .3f, null),
            ("world.drunk", "stageUp", .6f, 0f, .3f, null),
            ("world.sober", "stageDown", .6f, 0f, .3f, null),
            // The Day 3 stage sounds, for scenes that have no Day3Sfx of their own.
            ("drink", "drink", 1f, 0f, .1f, null), ("gulp", "gulp", 1f, 0f, .1f, null), ("bounce", "bounce", 1f, .04f, .08f, null),
            ("cap", "cap", 1f, 0f, .1f, null), ("crumble", "crumble", 1f, .05f, .08f, null), ("crash", "crash", 1f, 0f, .1f, null),
            ("reveal", "reveal", 1f, 0f, .1f, null), ("warn", "warn", 1f, 0f, .1f, null), ("tick", "tick", 1f, 0f, .05f, null),
            // Day 5 metro (synthesised with ffmpeg, 2026-12-03).
            ("train.warn", "train-warn", .55f, 0f, .8f, null), ("train.pass", "train-pass", .7f, .03f, 1f, null), ("launch", "launch", .7f, .05f, .1f, null),
            ("ready", "ready", 1f, 0f, .1f, null), ("deny", "deny", 1f, 0f, .1f, null), ("break", "break", 1f, .05f, .05f, null),
        };

        [MenuItem("Over My Dead Body/Audio/Build Game Sfx Library")]
        public static void FromMenu() => Debug.Log(Build());

        public static string Build()
        {
            var clips = AssetDatabase.FindAssets("t:AudioClip", Folders).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c != null && c.name.LastIndexOf('-') > 0)
                .GroupBy(c => c.name.Substring(0, c.name.LastIndexOf('-'))).ToDictionary(g => g.Key, g => g.OrderBy(c => c.name).ToArray());
            var lib = AssetDatabase.LoadAssetAtPath<GameSfxLibrary>(LibraryAsset);
            if (lib == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LibraryAsset));
                lib = ScriptableObject.CreateInstance<GameSfxLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryAsset);
            }
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(Mixer);
            lib.output = mixer != null ? mixer.FindMatchingGroups("Master").FirstOrDefault() : null;
            var missing = Table.Where(t => !clips.ContainsKey(t.file)).Select(t => t.file).ToArray();
            lib.cues = Table.Where(t => clips.ContainsKey(t.file)).Select(t => new GameSfxLibrary.Cue
            {
                name = t.cue, clips = clips[t.file], volume = t.volume, pitchJitter = t.jitter, minInterval = t.gap, yieldTo = t.yieldTo ?? new string[0],
            }).ToArray();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return $"Game sfx library: {lib.cues.Length} cues" + (missing.Length > 0 ? ", missing " + string.Join(", ", missing) : "");
        }
    }
}
