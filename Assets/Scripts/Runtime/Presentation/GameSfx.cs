using System;
using System.Collections.Generic;
using OverMyDeadBody.Abilities;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody
{
    // Sounds that belong to no single character: menus, dialogue, rooms, world changes, death kinds, checkpoints, level clear.
    // Works in every scene: the library lives in Resources, the player is created on first use.
    public sealed class GameSfx : MonoBehaviour
    {
        public const string LibraryPath = "Audio/GameSfxLibrary";
        public static bool Enabled = true;
        private const int Voices = 8;

        private static GameSfx host;
        private static GameSfxLibrary library;
        private readonly AudioSource[] voices = new AudioSource[Voices];
        private readonly Dictionary<string, GameSfxLibrary.Cue> cues = new();
        private readonly Dictionary<string, float> lastPlayed = new();
        private readonly Dictionary<string, int> lastClip = new();
        private readonly Dictionary<string, (float at, int step)> combo = new();
        private int nextVoice;
        private GameObject lastSelected;
        private CharacterAbilityController character;
        private Scene characterScene;
        private float nextLookup;

        public static string LastCue { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { host = null; library = null; LastCue = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            Host();
            Application.quitting -= Shutdown; Application.quitting += Shutdown; // DontSave objects would outlive Play mode in the Editor.
        }

        private static void Shutdown() { if (host != null) Destroy(host.gameObject); host = null; }

        private static GameSfx Host()
        {
            if (host != null) return host;
            var go = new GameObject("GameSfx") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            return host = go.AddComponent<GameSfx>();
        }

        public static bool Has(string cue) { Host(); return host.cues.ContainsKey(cue); }

        // Plays one variant of a cue. Cues listed in the cue's "yieldTo" stay silent if one of those just played.
        public static void Play(string cue, float volumeScale = 1f)
        {
            if (!Enabled || string.IsNullOrEmpty(cue) || !Application.isPlaying) return;
            Host().PlayCue(cue, volumeScale);
        }

        private void Awake()
        {
            library ??= Resources.Load<GameSfxLibrary>(LibraryPath);
            if (library != null) foreach (var c in library.cues) if (!string.IsNullOrEmpty(c.name) && c.clips != null && c.clips.Length > 0) cues[c.name] = c;
            AudioMixerGroup output = library != null ? library.output : null;
            for (int i = 0; i < Voices; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0f; s.dopplerLevel = 0f; s.priority = 64; s.outputAudioMixerGroup = output; s.ignoreListenerPause = true;
                voices[i] = s;
            }
        }

        private void PlayCue(string name, float volumeScale)
        {
            if (!cues.TryGetValue(name, out var cue)) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(name, out float last) && now - last < cue.minInterval) return;
            if (cue.yieldTo != null) foreach (var other in cue.yieldTo) if (lastPlayed.TryGetValue(other, out float t) && now - t < 0.35f) return;
            lastPlayed[name] = now; LastCue = name;
            // Avoid the same variant twice in a row.
            int pick = UnityEngine.Random.Range(0, cue.clips.Length);
            if (cue.clips.Length > 1 && lastClip.TryGetValue(name, out int prev) && pick == prev) pick = (pick + 1) % cue.clips.Length;
            lastClip[name] = pick;
            var v = voices[nextVoice]; nextVoice = (nextVoice + 1) % Voices;
            v.pitch = 1f + UnityEngine.Random.Range(-cue.pitchJitter, cue.pitchJitter);
            // Chains climb: each quick repeat of these cues plays a semitone higher (up to 7), then resets after a pause.
            if (name is "break" or "drink" or "gulp" or "bounce")
            {
                combo.TryGetValue(name, out var c);
                c.step = now - c.at < 1.4f ? Mathf.Min(c.step + 1, 7) : 0; c.at = now; combo[name] = c;
                v.pitch *= Mathf.Pow(1.0594631f, c.step);
            }
            v.clip = cue.clips[pick]; v.volume = Mathf.Clamp01(cue.volume * volumeScale);
            v.Play();
        }

        private void Update()
        {
            WatchMenuSelection();
            WatchWorldStage();
        }

        // Moving through any uGUI menu with arrows or a stick ticks.
        private void WatchMenuSelection()
        {
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            if (selected == lastSelected) return;
            bool moved = selected != null && lastSelected != null && selected.activeInHierarchy && lastSelected.activeInHierarchy;
            lastSelected = selected;
            if (moved) Play("ui.move");
        }

        private void WatchWorldStage()
        {
            Scene active = SceneManager.GetActiveScene();
            if ((character != null && characterScene == active) || Time.unscaledTime < nextLookup) return;
            nextLookup = Time.unscaledTime + 1f;
            if (character != null) character.WorldStageChanged -= OnWorldStage;
            character = LevelWorldState.FindSceneCharacter(active); characterScene = active;
            if (character != null) { character.WorldStageChanged += OnWorldStage; worldGrade = character.WorldGrade; }
        }

        private int worldGrade;
        private void OnWorldStage(int grade)
        {
            if (grade == worldGrade) return;
            Play(grade > worldGrade ? "world.drunk" : "world.sober");
            worldGrade = grade;
        }

        private void OnDestroy() { if (character != null) character.WorldStageChanged -= OnWorldStage; }
    }
}
