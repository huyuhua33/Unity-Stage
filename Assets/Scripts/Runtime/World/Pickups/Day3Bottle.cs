using UnityEngine;

namespace OverMyDeadBody
{
    // Drunk on touch; the level's respawn event restores the pickup.
    // The modular runner routes this through its grade mechanic; older runners retain feedback only.
    [DisallowMultipleComponent, RequireComponent(typeof(Collider2D))]
    public sealed class Day3Bottle : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        private bool taken;
        public bool IsTaken => taken;
        public event System.Action<Abilities.CharacterAbilityController> PickedUp;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (taken || !IsRunner(other)) return;
            if (other.attachedRigidbody.TryGetComponent<Abilities.CharacterAbilityController>(out var abilities))
            {
                int before = abilities.Grade;
                abilities.HandleAction("Drink");
                if (abilities.Grade == before) return;
            }
            taken = true;
            visual.enabled = false;
            Day3Sfx.Play("drink");
            PickedUp?.Invoke(abilities);
            abilities?.CompleteBottlePickup();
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
