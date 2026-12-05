using System;
using UnityEngine;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider2D))]
    public sealed class Day3AnchorBottle : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Sprite fullSprite;
        // A bottle spent on a fart comes back this long after, once Jim is off it (web rule).
        public const float RespawnDelay = BottleRespawn.Delay;
        private bool taken;
        private bool pickupAvailable = true;
        private BoxCollider2D trigger;
        private BottleRespawn respawn;
        private BottleRefillVisual refillVisual;
        private void Awake()
        {
            trigger = GetComponent<BoxCollider2D>();
            refillVisual = new BottleRefillVisual(visual);
        }
        private void Start() { Refresh(); PickupBob.Attach(visual, this); }
        public bool HoldsBody { get; private set; }
        public Vector2 WakePosition => (Vector2)transform.position + Vector2.up * 0.82f;
        public event Action<Day3BodyController> PickedUp;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!pickupAvailable || taken || respawn.Pending || other.attachedRigidbody == null ||
                !other.attachedRigidbody.TryGetComponent<Day3BodyController>(out var body)) return;
            var actor = body.GetComponent<CharacterAbilityController>();
            if (actor.Grade >= actor.GradeLimit) return;
            if (!actor.TrySetGrade(actor.Grade + 1)) return;
            body.SetAnchor(this);
            taken = true;
            Refresh();
            // A burst of sparkles where the bottle was.
            if (other.attachedRigidbody.TryGetComponent<Abilities.CharacterAbilityFx>(out var fx)) fx.PlayDust(transform.position, 12, 2.4f, new Color(1f, 0.9f, 0.45f, 0.95f));
            Day3Sfx.Play("drink");
            PickedUp?.Invoke(body);
            actor.CompleteBottlePickup();
        }

        internal void SetPickupAvailable(bool value)
        {
            pickupAvailable = value;
            visual.gameObject.SetActive(value);
        }

        public void HoldBody()
        {
            HoldsBody = true;
            taken = true;
            Refresh();
        }
        public void ReleaseBody() => ResetBottle();
        public void ResetBottle()
        {
            HoldsBody = false;
            taken = false;
            respawn = default;
            Refresh();
        }
        // Fart: the bottle was really spent, so it only returns after RespawnDelay and once Jim has stepped off it.
        public void RespawnLater(Collider2D runner)
        {
            if (!taken || HoldsBody) return;
            respawn.Schedule(runner, RespawnDelay);
        }
        // Body recalled: that was an undo, so the bottle is back at once. Jim, warped onto it, has to step off before it counts.
        public void Restore(Collider2D runner)
        {
            ResetBottle();
            Physics2D.SyncTransforms();
            if (runner != null && trigger.bounds.Intersects(runner.bounds))
            {
                respawn.Schedule(runner, 0f);
                Refresh();
            }
        }
        private void Update()
        {
            if (!HoldsBody && respawn.IsReady(trigger)) ResetBottle();
            refillVisual.Draw(taken || respawn.Pending, respawn.Fill);
        }
        private void Refresh()
        {
            if (visual == null) return;
            visual.enabled = !taken && !respawn.Pending;
            visual.sprite = fullSprite;
            if (fullSprite != null) visual.transform.localScale = Vector3.one * (Day3Room.TileSize / fullSprite.bounds.size.y);
        }
    }
}
