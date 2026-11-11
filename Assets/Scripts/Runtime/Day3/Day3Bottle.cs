using UnityEngine;

namespace OverMyDeadBody
{
    // Drunk on touch; comes back after a few seconds once the runner has stepped off its spot.
    // The drunk/sober world switch is not implemented yet, so a bottle only gives feedback for now.
    [DisallowMultipleComponent, RequireComponent(typeof(Collider2D))]
    public sealed class Day3Bottle : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField, Min(0f)] private float respawnSeconds = 3f;

        private bool taken, runnerInside;
        private double backAt;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsRunner(other)) return;
            runnerInside = true;
            if (taken) return;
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
