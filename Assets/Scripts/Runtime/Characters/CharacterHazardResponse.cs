using System;
using System.Collections;
using UniRx;
using UnityEngine;

namespace OverMyDeadBody
{
    public enum CharacterHazardKind { Generic, Electricity, BrokenGlass, Fall, Train, Bin, Drown }

    // A per-character reaction. Stage progress still owns checkpoints and respawning.
    [DisallowMultipleComponent, RequireComponent(typeof(PlatformerMotor), typeof(Rigidbody2D))]
    public sealed class CharacterHazardResponse : MonoBehaviour
    {
        [SerializeField] private RunnerAnimator visual;
        [SerializeField] private AnimationClip electrocute;
        [SerializeField] private AnimationClip glassDeath;
        [SerializeField] private AnimationClip impactDeath;
        [SerializeField] private AnimationClip drown;
        [SerializeField, Min(0f), Tooltip("Fall recovery delay when the Animator cannot play the death state.")]
        private float fallPauseSeconds = 0.2f;
        [SerializeField, Min(0f), Tooltip("After this, Jump or a skill key respawns without waiting for the whole animation.")]
        private float skippableAfter = 0.08f;
        // 小仔 2026-12-03: dying must not hold the player up. The animation is cut here and the runner respawns by itself.
        [SerializeField, Min(0.05f), Tooltip("Longest a hit death may hold the player before respawning by itself.")]
        private float maxHitSeconds = 0.4f;
        [SerializeField, Min(0.05f), Tooltip("Longest a fall death may hold the player.")]
        private float maxFallSeconds = 0.2f;

        public CharacterHazardKind CurrentState { get; private set; }
        public bool IsReacting { get; private set; }
        public bool CanSkip { get; private set; }
        public event Action StateChanged;

        private PlatformerMotor motor;
        private Rigidbody2D body;
        private Abilities.CharacterAbilityController character;
        private PlatformerInput input;
        private Coroutine sequence;
        private bool restoreMotor, restoreSimulation;
        private IDisposable skipListener;

        private void Awake()
        {
            motor = GetComponent<PlatformerMotor>();
            body = GetComponent<Rigidbody2D>();
            character = GetComponent<Abilities.CharacterAbilityController>();
            input = GetComponent<PlatformerInput>();
        }

        private void OnEnable() => motor.Respawned += CancelReaction;
        private void OnDisable()
        {
            motor.Respawned -= CancelReaction;
            CancelReaction();
        }

        public bool TryReact(CharacterHazardKind kind, Action onFinished)
        {
            if (IsReacting) return true; // Overlapping hazards cannot restart or bypass a reaction.
            AnimationClip clip = kind switch
            {
                CharacterHazardKind.Electricity => electrocute,
                CharacterHazardKind.BrokenGlass => glassDeath,
                CharacterHazardKind.Fall => null,
                CharacterHazardKind.Drown => drown,
                _ => impactDeath != null ? impactDeath : glassDeath
            };
            if (!isActiveAndEnabled || !motor.isActiveAndEnabled || !body.simulated ||
                visual == null || (clip == null && kind != CharacterHazardKind.Fall)) return false;

            restoreMotor = motor.enabled;
            restoreSimulation = body.simulated;
            CurrentState = kind;
            IsReacting = true;
            // Motor.OnDisable interrupts active skills and restores their gravity before freezing.
            motor.enabled = false;
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
            character?.RequestFx(Abilities.AbilityFxCues.Death, body.position, Vector2.zero);
            StateChanged?.Invoke();
            float fallbackSeconds = kind == CharacterHazardKind.Fall ? fallPauseSeconds : clip.length;
            sequence = StartCoroutine(FinishReaction(kind, fallbackSeconds, onFinished));
            return true;
        }

        private IEnumerator FinishReaction(CharacterHazardKind kind, float fallbackSeconds, Action onFinished)
        {
            bool skipPressed = false;
            float skipAt = Time.time + skippableAfter;
            float endAt = Time.time + (kind == CharacterHazardKind.Fall ? maxFallSeconds : maxHitSeconds);
            if (input != null)
            {
                skipListener = input.ActionPressed.Subscribe(action =>
                {
                    if (Time.time >= skipAt && action is "Jump" or "Shadow" or "Sober" or "Drink")
                        skipPressed = true;
                });
            }

            // Polled every frame; also flips CanSkip so the HUD can show the skip hint.
            yield return visual.PlayHazardAnimation(kind, fallbackSeconds, () =>
            {
                if (!CanSkip && Time.time >= skipAt) { CanSkip = true; StateChanged?.Invoke(); }
                return skipPressed || Time.time >= endAt;
            });

            ClearSkipListener();
            sequence = null;
            Restore();
            onFinished?.Invoke();
        }

        public void CancelReaction()
        {
            if (sequence != null) StopCoroutine(sequence);
            sequence = null;
            ClearSkipListener();
            Restore();
        }

        private void ClearSkipListener()
        {
            skipListener?.Dispose();
            skipListener = null;
        }

        private void Restore()
        {
            if (!IsReacting) return;
            IsReacting = false;
            CanSkip = false;
            CurrentState = CharacterHazardKind.Generic;
            body.simulated = restoreSimulation;
            motor.enabled = restoreMotor;
            visual.ClearHazardState();
            StateChanged?.Invoke();
        }
    }
}
