using System;
using UniRx;
using UnityEngine;

namespace OverMyDeadBody
{
    // Plays the Day 3 sound cues. Each cue holds the "<event>-<n>" variants and picks one at random.
    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class Day3Sfx : MonoBehaviour
    {
        [Serializable]
        public struct Cue
        {
            public string name;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume;
        }

        [SerializeField] private Cue[] cues = Array.Empty<Cue>();
        [SerializeField, Tooltip("Jump, air jump (fart) and landing sounds follow this runner.")]
        private PlatformerMotor runner;

        private static Day3Sfx active;
        private readonly CompositeDisposable subscriptions = new();
        private AudioSource source;

        public static void Play(string cue)
        {
            if (active != null)
                active.PlayCue(cue);
        }

        private void Awake() => source = GetComponent<AudioSource>();

        private void OnEnable()
        {
            active = this;
            if (runner == null)
                return;

            runner.Jumped.Subscribe(_ => PlayCue("jump")).AddTo(subscriptions);
            runner.AirJumped.Subscribe(_ => PlayCue("fart")).AddTo(subscriptions);
            runner.Grounded.Skip(1).Where(grounded => grounded).Subscribe(_ => PlayCue("land")).AddTo(subscriptions);
        }

        private void OnDisable()
        {
            subscriptions.Clear();
            if (active == this)
                active = null;
        }

        public void PlayCue(string name)
        {
            foreach (Cue cue in cues)
            {
                if (cue.name != name || cue.clips.Length == 0)
                    continue;

                source.PlayOneShot(cue.clips[UnityEngine.Random.Range(0, cue.clips.Length)], cue.volume);
                return;
            }
        }
    }
}
