using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    // Audio is a presentation listener, sharing the same authored cue profile as visual FX.
    [DefaultExecutionOrder(100), DisallowMultipleComponent]
    public sealed class CharacterAudioFx : MonoBehaviour
    {
        [SerializeField] private AbilityFxProfile profile;
        [SerializeField] private AudioSource sourcePrefab;
        private readonly CompositeDisposable subscriptions = new();
        private readonly Dictionary<string, int> previousClips = new(StringComparer.Ordinal);
        private readonly System.Random variation = new();
        private CharacterAbilityController character;
        private AudioSource actionSource, deathSource;

        public AbilityFxProfile Profile => profile;
        public AudioSource SourcePrefab => sourcePrefab;
        public AudioSource ActionSource => actionSource;
        public AudioSource DeathSource => deathSource;
        public int PlayedSoundCount { get; private set; }
        public string LastCue { get; private set; }
        public AudioClip LastClip { get; private set; }

        private void Awake() => character = GetComponent<CharacterAbilityController>();

        private void OnEnable()
        {
            if (character == null) return; // The opening's UI character publishes cues explicitly.
            character.FxRequested += Play;
            character.SkillEnded += OnSkillEnded;
            character.RuntimeReset += ClearActions;
            character.Motor.Jumped.Subscribe(_ => Emit(AbilityFxCues.Jump)).AddTo(subscriptions);
            character.Motor.AirJumped.Where(_ => PlatformerMotor.UnlimitedJumps && !character.Motor.AirJumpEnabled)
                .Subscribe(_ => Emit(AbilityFxCues.AirJump)).AddTo(subscriptions);
            character.Motor.Grounded.Skip(1).Where(grounded => grounded).Subscribe(_ => Emit(AbilityFxCues.Land)).AddTo(subscriptions);
        }

        private void OnDisable()
        {
            subscriptions.Clear();
            if (character != null)
            {
                character.FxRequested -= Play;
                character.SkillEnded -= OnSkillEnded;
                character.RuntimeReset -= ClearActions;
            }
            StopAllSounds();
        }

        public void StopAllSounds()
        {
            ClearActions();
            if (deathSource != null) deathSource.Stop();
        }

        private void Emit(string cue) => PlayCue(cue);

        public void PlayCue(string cue)
        {
            if (character != null) character.RequestFx(cue, character.Body.position, Vector2.zero);
            else Play(new AbilityFxEvent(cue, transform.position, Vector2.zero));
        }

        private void OnSkillEnded(string id, bool cancelled)
        {
            if (cancelled) ClearActions();
        }

        private void ClearActions()
        {
            if (actionSource != null) actionSource.Stop();
            // A death one-shot must finish even when its checkpoint respawn is immediate.
        }

        private bool EnsureSources()
        {
            if (profile == null || sourcePrefab == null || profile.SoundOutput == null) return false;
            if (actionSource == null)
            {
                actionSource = Instantiate(sourcePrefab, transform, false);
                actionSource.name = "Player Audio FX";
            }
            if (deathSource == null)
            {
                deathSource = Instantiate(sourcePrefab, transform, false);
                deathSource.name = "Death Audio FX";
                deathSource.priority = 64;
            }
            actionSource.outputAudioMixerGroup = deathSource.outputAudioMixerGroup = profile.SoundOutput;
            return true;
        }

        private void Play(AbilityFxEvent cue)
        {
            if (!isActiveAndEnabled || profile == null) return;
            AbilityFxProfile.Style style = profile.Find(cue.Cue);
            if (style == null || style.soundClips == null || style.soundClips.Length == 0 || !EnsureSources()) return;
            int count = style.soundClips.Length;
            int index = variation.Next(count);
            if (count > 1 && previousClips.TryGetValue(cue.Cue, out int previous) && index == previous)
                index = (index + 1 + variation.Next(count - 1)) % count;
            AudioClip clip = style.soundClips[index];
            if (clip == null) return;
            previousClips[cue.Cue] = index;
            bool death = cue.Cue == AbilityFxCues.Death;
            AudioSource source = death ? deathSource : actionSource;
            if (death)
            {
                ClearActions();
                deathSource.Stop();
            }
            source.PlayOneShot(clip, Mathf.Pow(10f, style.soundGainDb / 20f));
            PlayedSoundCount++;
            LastCue = cue.Cue;
            LastClip = clip;
        }
    }
}
