using System;
using UnityEngine;
using UnityEngine.Audio;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/FX Profile")]
    public sealed class AbilityFxProfile : ScriptableObject
    {
        [Serializable]
        public sealed class Style
        {
            public string cue;
            [ColorUsage(true, true)] public Color color = Color.white;
            [Range(0, 64)] public int particles = 16;
            [Min(0f)] public float speed = 3f;
            [Min(0.05f)] public float lifetime = 0.4f;
            [Min(0.01f)] public float size = 0.16f;
            [Range(0f, 2f)] public float directionBias;
            [Min(0f)] public float ringRadius = 1f;
            [Min(0f)] public float flowSeconds;
            [Range(0f, 100f)] public float flowRate = 45f;
            [Min(0f)] public float trailSeconds;
            [Min(0f)] public float afterimageSeconds;
            public AudioClip[] soundClips = Array.Empty<AudioClip>();
            [Range(-80f, 0f)] public float soundGainDb = -6f;
        }

        [SerializeField] private Material particleMaterial;
        [SerializeField] private Material ribbonMaterial;
        [SerializeField] private AudioMixerGroup soundOutput;
        [SerializeField] private Style[] styles =
        {
            new() { cue = AbilityFxCues.Fart, color = new Color(0.55f, 0.9f, 0.35f), particles = 18, speed = 3f, directionBias = 1f, ringRadius = 0.8f },
            new() { cue = AbilityFxCues.Lift, color = new Color(0.73f, 0.45f, 1f), particles = 12, speed = 1.5f, ringRadius = 0.9f },
            new() { cue = AbilityFxCues.Throw, color = new Color(1f, 0.65f, 0.23f), particles = 28, speed = 5f, ringRadius = 1.4f, directionBias = 0.8f, trailSeconds = 0.85f, afterimageSeconds = 0.5f },
            new() { cue = AbilityFxCues.Charge, color = new Color(0.20f, 0.85f, 1f), particles = 24, speed = 3.8f, directionBias = 1.1f, ringRadius = 1.2f, flowSeconds = 0.7f, trailSeconds = 0.9f, afterimageSeconds = 0.7f },
            new() { cue = AbilityFxCues.ChargeEnd, color = new Color(0.45f, 0.90f, 1f), particles = 12, speed = 3f, lifetime = 0.3f, ringRadius = 0.7f },
            new() { cue = AbilityFxCues.Ascend, color = new Color(0.75f, 1f, 0.25f), particles = 40, speed = 5f, directionBias = 1.4f, lifetime = 0.6f, size = 0.22f, ringRadius = 1.7f, flowSeconds = 0.45f, flowRate = 65f, trailSeconds = 0.55f, afterimageSeconds = 0.45f },
            new() { cue = AbilityFxCues.GradeUp, color = new Color(0.75f, 0.45f, 1f), particles = 16, speed = 2.5f, ringRadius = 1.3f },
            new() { cue = AbilityFxCues.GradeDown, color = new Color(0.35f, 0.9f, 0.65f), particles = 10, speed = 1.7f, ringRadius = 0.9f },
            new() { cue = AbilityFxCues.WorldShift, color = new Color(0.8f, 0.55f, 1f), particles = 28, speed = 3.5f, lifetime = 0.6f, ringRadius = 2f },
            new() { cue = AbilityFxCues.Impact, color = new Color(1f, 0.8f, 0.3f), particles = 32, speed = 5.5f, size = 0.2f, ringRadius = 1.5f },
        };
        // Drunk grade colours sampled from Jimmy's palettes (Variants/Teal, Variants/Purple). Grade FX use these so the burst
        // matches the body colour: going up shows the new grade, going down (fart) shows the grade just lost.
        [SerializeField, Tooltip("Index 0 = 1 bottle (teal), 1 = 2 bottles (purple)")]
        private Color[] gradeColors = { new(0.16f, 0.82f, 0.82f), new(0.75f, 0.56f, 1f) };
        public bool TryGradeColor(int grade, out Color color)
        {
            bool ok = grade >= 1 && grade <= gradeColors.Length;
            color = ok ? gradeColors[grade - 1] : default;
            return ok;
        }
        public Material ParticleMaterial => particleMaterial;
        public Material RibbonMaterial => ribbonMaterial;
        public AudioMixerGroup SoundOutput => soundOutput;
        public Style Find(string cue)
        {
            foreach (Style style in styles) if (style != null && style.cue == cue) return style;
            return null;
        }
    }
}
