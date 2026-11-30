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
        [SerializeField] private Sprite emptySprite;
        private bool taken;
        public bool HoldsBody { get; private set; }
        public Vector2 WakePosition => (Vector2)transform.position + Vector2.up * 0.82f;
        public event Action<Day3BodyController> PickedUp;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (taken || other.attachedRigidbody == null ||
                !other.attachedRigidbody.TryGetComponent<Day3BodyController>(out var body)) return;
            var actor = body.GetComponent<CharacterAbilityController>();
            if (actor.Grade >= actor.MaximumGrade) return;
            if (!actor.TrySetGrade(actor.Grade + 1)) return;
            body.SetAnchor(this);
            taken = true;
            Refresh();
            Day3Sfx.Play("drink");
            PickedUp?.Invoke(body);
        }
        public void HoldBody()
        {
            HoldsBody = true;
            taken = true;
            Refresh();
        }
        public void ReleaseBody() => HoldsBody = false;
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
