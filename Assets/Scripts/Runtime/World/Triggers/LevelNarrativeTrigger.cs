using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    // Dialogue-only area. Mechanism colliders keep their own geometry and behavior.
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider2D))]
    public sealed class LevelNarrativeTrigger : MonoBehaviour
    {
        [SerializeField] private LevelNarrative story;
        [SerializeField] private string entryId;
        [SerializeField, Tooltip("Wait until the actor's complete collider is inside this area.")]
        private bool fullActorInside = true;

        private readonly HashSet<Collider2D> occupants = new();
        private BoxCollider2D area;
        private bool requested;
        public LevelNarrative Story => story;
        public string EntryId => entryId;

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
        private void Awake() => area = GetComponent<BoxCollider2D>();
        private void OnEnable()
        {
            if (story != null && story.Actor != null) story.Actor.Respawned += ResetTrigger;
        }
        private void OnTriggerEnter2D(Collider2D other) => TryEnter(other);
        private void OnTriggerStay2D(Collider2D other) => TryEnter(other);
        private void TryEnter(Collider2D other)
        {
            if (!isActiveAndEnabled || story == null || !story.isActiveAndEnabled || story.Actor == null || other.isTrigger || other.attachedRigidbody == null ||
                !other.attachedRigidbody.TryGetComponent(out PlatformerMotor actor) || actor != story.Actor) return;
            occupants.Add(other);
            if (requested || string.IsNullOrWhiteSpace(entryId)) return;
            if (fullActorInside)
            {
                Bounds bounds = other.bounds;
                if (!area.OverlapPoint(new Vector2(bounds.min.x, bounds.min.y)) ||
                    !area.OverlapPoint(new Vector2(bounds.min.x, bounds.max.y)) ||
                    !area.OverlapPoint(new Vector2(bounds.max.x, bounds.min.y)) ||
                    !area.OverlapPoint(new Vector2(bounds.max.x, bounds.max.y))) return;
            }
            requested = true;
            story.Request(entryId);
        }
        private void OnTriggerExit2D(Collider2D other)
        {
            occupants.Remove(other);
            if (occupants.Count == 0) requested = false;
        }
        public void ResetTrigger() { occupants.Clear(); requested = false; }
        private void OnDisable()
        {
            if (story != null && story.Actor != null) story.Actor.Respawned -= ResetTrigger;
            ResetTrigger();
        }
        private void OnDrawGizmosSelected()
        {
            var box = GetComponent<BoxCollider2D>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.9f, 0.45f, 1f, 0.9f);
            Gizmos.DrawWireCube(box.offset, box.size);
        }
    }
}
