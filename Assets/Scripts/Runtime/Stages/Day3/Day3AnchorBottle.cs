using UnityEngine;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider2D))]
    public sealed class Day3AnchorBottle : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Sprite fullSprite;
        [SerializeField] private Sprite emptySprite;
        [SerializeField, Min(0f)] private float respawnSeconds = 3f;
        private Day3BodyController owner;
        private bool taken, inside, armed;
        private float readyAt;
        public bool HoldsBody => owner != null;
        public Vector2 WakePosition => (Vector2)transform.position + Vector2.up * 0.82f;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent<Day3BodyController>(out var body)) return;
            inside = true;
            if (HoldsBody)
            {
                if (armed && owner == body) body.Recall(this);
                return;
            }
            if (taken) return;
            var actor = body.GetComponent<CharacterAbilityController>();
            if (actor.Grade >= actor.MaximumGrade) return;
            body.SetAnchor(this);
            if (!actor.TrySetGrade(1)) return;
            taken = true;
            readyAt = Time.time + respawnSeconds;
            Refresh();
            Day3Sfx.Play("drink");
        }
        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent<Day3BodyController>(out _)) return;
            inside = false;
            if (HoldsBody) armed = true;
        }
        private void Update()
        {
            if (!HoldsBody && taken && !inside && Time.time >= readyAt) ResetBottle();
        }
        public void HoldBody(Day3BodyController body)
        {
            owner = body;
            taken = true;
            armed = false;
            Refresh();
        }
        public void ReleaseBody()
        {
            owner = null;
            taken = false;
            armed = false;
            Refresh();
        }
        public void ResetBottle() => ReleaseBody();
        private void Refresh()
        {
            if (visual == null) return;
            visual.sprite = taken ? emptySprite : fullSprite;
            if (visual.sprite != null) visual.transform.localScale = Vector3.one * (Day3Room.TileSize / visual.sprite.bounds.size.y);
        }
    }
}
