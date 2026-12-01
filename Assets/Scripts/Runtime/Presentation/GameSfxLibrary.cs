using System;
using UnityEngine;
using UnityEngine.Audio;

namespace OverMyDeadBody
{
    // Built by Over My Dead Body > Audio > Build Game Sfx Library from the clips in Assets/Audio/Sfx and Assets/Audio/Day3/Sfx.
    [CreateAssetMenu(menuName = "Over My Dead Body/Game Sfx Library")]
    public sealed class GameSfxLibrary : ScriptableObject
    {
        [Serializable]
        public struct Cue
        {
            public string name;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume;
            [Range(0f, 0.5f), Tooltip("Random pitch change, ± this much.")] public float pitchJitter;
            [Min(0f), Tooltip("Seconds before the same cue can play again.")] public float minInterval;
            [Tooltip("Stay silent if one of these cues played in the last 0.35 s.")] public string[] yieldTo;
        }

        public AudioMixerGroup output;
        public Cue[] cues = Array.Empty<Cue>();
    }
}
