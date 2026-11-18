using UnityEngine;

namespace OverMyDeadBody
{
    // Drunk on touch; comes back after a few seconds once the runner has stepped off its spot.
    // The modular runner routes this through its grade mechanic; older runners retain feedback only.
    [DisallowMultipleComponent, RequireComponent(typeof(Collider2D))]
    public sealed class Day3Bottle : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField, Min(0f)] private float respawnSeconds = 3f;

        private bool taken, runnerInside;
        private double backAt;
        public bool IsTaken => taken;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsRunner(other)) return;
            runnerInside = true;
            if (taken) return;
            if (other.attachedRigidbody.TryGetComponent<Abilities.CharacterAbilityController>(out var abilities))
            {
                int before = abilities.Grade;
                abilities.HandleAction("Drink");
                if (abilities.Grade == before) return;
            }
            taken = true;
            backAt = Time.timeAsDouble + respawnSeconds;
            visual.enabled = false;
            Day3Sfx.Play("drink");
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (IsRunner(other)) runnerInside = false;
        }

        private void Update()
        {
            if (taken && !runnerInside && Time.timeAsDouble >= backAt)
                ResetBottle();
        }

        public void ResetBottle()
        {
            taken = false;
            visual.enabled = true;
        }

        private static bool IsRunner(Collider2D other) =>
            other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent<PlatformerMotor>(out _);
    }
}
