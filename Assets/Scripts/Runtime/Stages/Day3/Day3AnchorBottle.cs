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
        private Day3BodyController owner;
        private bool taken, armed;
        public bool HoldsBody => owner != null;
        public Vector2 WakePosition => (Vector2)transform.position + Vector2.up * 0.82f;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent<Day3BodyController>(out var body)) return;
            if (HoldsBody)
            {
                if (armed && owner == body) body.Recall(this);
                return;
            }
            if (taken) return;
            var actor = body.GetComponent<CharacterAbilityController>();
            if (actor.Grade >= actor.MaximumGrade) return;
            if (!actor.TrySetGrade(1)) return;
            body.SetAnchor(this);
            taken = true;
            Refresh();
            Day3Sfx.Play("drink");
        }
        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent<Day3BodyController>(out _)) return;
            if (HoldsBody) armed = true;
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
            armed = false;
        }
        public void ResetBottle()
        {
            ReleaseBody();
            taken = false;
            Refresh();
        }
        private void Refresh()
        {
            if (visual == null) return;
            visual.sprite = taken ? emptySprite : fullSprite;
            if (visual.sprite != null) visual.transform.localScale = Vector3.one * (Day3Room.TileSize / visual.sprite.bounds.size.y);
        }
    }
}
