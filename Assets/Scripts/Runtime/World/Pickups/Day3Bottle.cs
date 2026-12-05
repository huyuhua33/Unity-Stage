using UnityEngine;

namespace OverMyDeadBody
{
    // Day2 uses the grade increase to remember which physical bottle the runner is carrying.
    [DisallowMultipleComponent, RequireComponent(typeof(Collider2D))]
    public sealed class Day3Bottle : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        private Collider2D trigger;
        private Abilities.CharacterAbilityController holder;
        private int pickupGrade;
        private BottleRespawn respawn;
        private BottleRefillVisual refillVisual;
        private bool taken;
        private bool pickupAvailable = true;
        public bool IsTaken => taken;
        public event System.Action<Abilities.CharacterAbilityController> PickedUp;

        private void Awake()
        {
            trigger = GetComponent<Collider2D>();
            refillVisual = new BottleRefillVisual(visual);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!pickupAvailable || taken || !IsRunner(other)) return;
            if (other.attachedRigidbody.TryGetComponent<Abilities.CharacterAbilityController>(out var abilities))
            {
                int before = abilities.Grade;
                abilities.HandleAction("Drink");
                if (abilities.Grade == before) return;
                pickupGrade = abilities.Grade;
                holder = abilities;
                holder.GradeChanged += OnGradeChanged;
            }
            taken = true;
            visual.enabled = false;
            // A burst of sparkles where the bottle was.
            if (other.attachedRigidbody.TryGetComponent<Abilities.CharacterAbilityFx>(out var fx)) fx.PlayDust(transform.position, 12, 2.4f, new Color(1f, 0.9f, 0.45f, 0.95f));
            Day3Sfx.Play("drink");
            PickedUp?.Invoke(abilities);
            abilities?.CompleteBottlePickup();
        }

        private void Start() => PickupBob.Attach(visual, this);

        internal void SetPickupAvailable(bool value)
        {
            pickupAvailable = value;
            visual.gameObject.SetActive(value);
        }

        private void OnGradeChanged(int grade)
        {
            if (grade >= pickupGrade) return;
            respawn.Schedule(holder.Shape, BottleRespawn.Delay);
            ReleaseHolder();
        }

        private void Update()
        {
            if (respawn.IsReady(trigger)) ResetBottle();
            refillVisual.Draw(taken || respawn.Pending, respawn.Fill);
        }

        private void ReleaseHolder()
        {
            if (holder != null) holder.GradeChanged -= OnGradeChanged;
            holder = null;
        }

        private void OnDestroy() => ReleaseHolder();

        public void ResetBottle()
        {
            ReleaseHolder();
            respawn = default;
            taken = false;
            visual.enabled = true;
        }

        private static bool IsRunner(Collider2D other) =>
            other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent<PlatformerMotor>(out _);
    }
}
