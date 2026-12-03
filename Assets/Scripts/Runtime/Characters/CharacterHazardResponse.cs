using System;
using UnityEngine;

namespace OverMyDeadBody
{
    public enum CharacterHazardKind { Generic, Electricity, BrokenGlass, Fall, Train, Bin, Drown }

    // A per-character reaction. Stage progress still owns checkpoints and respawning.
    // 小仔 2026-12-04: dying never holds the player. A DeathCorpse plays the death where it happened and the runner respawns at once.
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D))]
    public sealed class CharacterHazardResponse : MonoBehaviour
    {
        [SerializeField] private RunnerAnimator visual;
        [SerializeField] private AnimationClip electrocute;
        [SerializeField] private AnimationClip glassDeath;
        [SerializeField] private AnimationClip impactDeath;
        [SerializeField] private AnimationClip drown;
        [SerializeField, Min(0f), Tooltip("Corpse time for a fall when the Animator cannot play the death state.")]
        private float fallPauseSeconds = 0.2f;

        private Rigidbody2D body;
        private Abilities.CharacterAbilityController character;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            character = GetComponent<Abilities.CharacterAbilityController>();
        }

        public bool TryReact(CharacterHazardKind kind, Action onFinished)
        {
            AnimationClip clip = kind switch
            {
                CharacterHazardKind.Electricity => electrocute,
                CharacterHazardKind.BrokenGlass => glassDeath,
                CharacterHazardKind.Fall => null,
                CharacterHazardKind.Drown => drown,
                _ => impactDeath != null ? impactDeath : glassDeath
            };
            if (!isActiveAndEnabled || visual == null || (clip == null && kind != CharacterHazardKind.Fall)) return false;

            Vector2 at = body.position;
            visual.SpawnCorpse(kind, kind == CharacterHazardKind.Fall ? fallPauseSeconds : clip.length);
            onFinished?.Invoke();
            // After the respawn: its runtime reset clears live FX, so the burst would vanish if sent first.
            character?.RequestFx(Abilities.AbilityFxCues.Death, at, Vector2.zero);
            return true;
        }
    }
}
