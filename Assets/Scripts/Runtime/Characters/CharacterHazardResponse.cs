using System;
using System.Collections;
using UnityEngine;

namespace OverMyDeadBody
{
    public enum CharacterHazardKind { Generic, Electricity, BrokenGlass, Fall }

    // A per-character reaction. Stage progress still owns checkpoints and respawning.
    [DisallowMultipleComponent, RequireComponent(typeof(PlatformerMotor), typeof(Rigidbody2D))]
    public sealed class CharacterHazardResponse : MonoBehaviour
    {
        [SerializeField] private RunnerAnimator visual;
        [SerializeField] private AnimationClip electrocute;
        [SerializeField] private AnimationClip glassDeath;
        [SerializeField, Min(0f)] private float fallPauseSeconds = 0.85f;
        [SerializeField, Min(0f), Tooltip("After this, Jump or a skill key respawns without waiting for the whole animation.")]
        private float skippableAfter = 0.3f;

        public CharacterHazardKind CurrentState { get; private set; }
        public bool IsReacting => CurrentState != CharacterHazardKind.Generic;
        public event Action StateChanged;

        private PlatformerMotor motor;
        private Rigidbody2D body;
        private Abilities.CharacterAbilityController character;
        private PlatformerInput input;
        private Coroutine sequence;
        private bool restoreMotor, restoreSimulation, skipPressed;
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
            AnimationClip clip = kind == CharacterHazardKind.Electricity ? electrocute
                : kind == CharacterHazardKind.BrokenGlass ? glassDeath : null;
            if (!isActiveAndEnabled || !motor.isActiveAndEnabled || !body.simulated ||
                visual == null || (clip == null && kind != CharacterHazardKind.Fall)) return false;

            restoreMotor = motor.enabled;
            restoreSimulation = body.simulated;
            CurrentState = kind;
            // Motor.OnDisable interrupts active skills and restores their gravity before freezing.
            motor.enabled = false;
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
            if (kind != CharacterHazardKind.Fall) visual.SetHazardState(kind);
            character?.RequestFx(Abilities.AbilityFxCues.Death, body.position, Vector2.zero);
            StateChanged?.Invoke();
            sequence = StartCoroutine(FinishAfter(kind == CharacterHazardKind.Fall ? fallPauseSeconds : clip.length, onFinished));
            return true;
        }

        private static bool Skips(string action) => action is "Jump" or "Shadow" or "Sober" or "Drink";

        private IEnumerator FinishAfter(float seconds, Action onFinished)
        {
            skipPressed = false;
            skipListener?.Dispose();
            if (input != null) skipListener = UniRx.ObservableExtensions.Subscribe(input.ActionPressed, a => skipPressed |= Skips(a));
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (t >= skippableAfter && skipPressed) break;
                if (t < skippableAfter) skipPressed = false; // Presses during the hit itself do not count.
                yield return null;
            }
            skipListener?.Dispose(); skipListener = null;
            sequence = null;
            Restore();
            onFinished?.Invoke();
        }

        public void CancelReaction()
        {
            if (sequence != null) StopCoroutine(sequence);
            sequence = null;
            skipListener?.Dispose(); skipListener = null;
            Restore();
        }

        private void Restore()
        {
            if (!IsReacting) return;
            CurrentState = CharacterHazardKind.Generic;
            body.simulated = restoreSimulation;
            motor.enabled = restoreMotor;
            visual.SetHazardState(CharacterHazardKind.Generic);
            StateChanged?.Invoke();
        }
    }
}
