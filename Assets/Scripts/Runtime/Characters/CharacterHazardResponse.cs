using System;
using System.Collections;
using UnityEngine;

namespace OverMyDeadBody
{
    public enum CharacterHazardKind { Generic, Electricity, BrokenGlass, Fall, Train, Bin, Drown }

    // A per-character reaction. Stage progress still owns checkpoints and respawning.
    // 2026-12-04: a DeathCorpse plays the death where it happened; the runner hides, holds respawnDelay, then respawns.
    [DisallowMultipleComponent, RequireComponent(typeof(PlatformerMotor), typeof(Rigidbody2D))]
    public sealed class CharacterHazardResponse : MonoBehaviour
    {
        [SerializeField] private RunnerAnimator visual;
        [SerializeField] private AnimationClip electrocute;
        [SerializeField] private AnimationClip glassDeath;
        [SerializeField] private AnimationClip impactDeath;
        [SerializeField] private AnimationClip drown;
        [SerializeField, Min(0f), Tooltip("Corpse time for a fall when the Animator cannot play the death state.")]
        private float fallPauseSeconds = 0.2f;
        [SerializeField, Min(0f), Tooltip("Pause between dying and the checkpoint respawn (Chris 2026-12-04).")]
        private float respawnDelay = 0.2f;

        public bool IsDying { get; private set; }

        private PlatformerMotor motor;
        private Rigidbody2D body;
        private Abilities.CharacterAbilityController character;
        private Coroutine wait;
        private bool restoreMotor, restoreSimulation;

        private void Awake()
        {
            motor = GetComponent<PlatformerMotor>();
            body = GetComponent<Rigidbody2D>();
            character = GetComponent<Abilities.CharacterAbilityController>();
        }

        // R (or anything else) respawning during the pause ends it without a second respawn.
        private void OnEnable() => motor.Respawned += EndPause;
        private void OnDisable()
        {
            motor.Respawned -= EndPause;
            EndPause();
        }

        public bool TryReact(CharacterHazardKind kind, Action onFinished)
        {
            if (IsDying) return true;
            AnimationClip clip = kind switch
            {
                CharacterHazardKind.Electricity => electrocute,
                CharacterHazardKind.BrokenGlass => glassDeath,
                CharacterHazardKind.Fall => null,
                CharacterHazardKind.Drown => drown,
                _ => impactDeath != null ? impactDeath : glassDeath
            };
            if (!isActiveAndEnabled || visual == null || (clip == null && kind != CharacterHazardKind.Fall)) return false;

            visual.SpawnCorpse(kind, kind == CharacterHazardKind.Fall ? fallPauseSeconds : clip.length);
            character?.RequestFx(Abilities.AbilityFxCues.Death, body.position, Vector2.zero);
            if (respawnDelay <= 0f) { onFinished?.Invoke(); return true; }

            IsDying = true;
            restoreMotor = motor.enabled;
            restoreSimulation = body.simulated;
            // Motor.OnDisable interrupts active skills before freezing; the corpse stands in for the hidden runner.
            motor.enabled = false;
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
            visual.SetHidden(true);
            wait = StartCoroutine(RespawnAfterPause(onFinished));
            return true;
        }

        private IEnumerator RespawnAfterPause(Action onFinished)
        {
            yield return new WaitForSeconds(respawnDelay);
            wait = null;
            EndPause();
            onFinished?.Invoke();
        }

        private void EndPause()
        {
            if (wait != null) { StopCoroutine(wait); wait = null; }
            if (!IsDying) return;
            IsDying = false;
            body.simulated = restoreSimulation;
            motor.enabled = restoreMotor;
            visual.SetHidden(false);
        }
    }
}
