using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    public enum SkillImpactKind { Charge, Ascend }

    // Per-character buffers; no scene-wide searches or allocations on the physics tick.
    public sealed class AbilityPhysics
    {
        private readonly CharacterAbilityController character;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[32];
        private readonly ContactFilter2D filter;
        public AbilityPhysics(CharacterAbilityController character)
        {
            this.character = character;
            filter = new ContactFilter2D { useTriggers = false };
        }

        public float ClearDistance(Vector2 direction, float distance, SkillImpactKind? impact = null)
        {
            if (distance <= 0f || character.Shape == null) return distance;
            float clear = distance;
            int count = character.Shape.Cast(direction.normalized, filter, hits, distance);
            if (count == hits.Length) return 0f;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                if (hit.collider.attachedRigidbody == character.Body || Vector2.Dot(hit.normal, direction) >= -0.01f) continue;
                SkillImpactTarget target = hit.collider.GetComponentInParent<SkillImpactTarget>();
                if (impact.HasValue && target != null && target.TryImpact(character, impact.Value)) continue;
                clear = Mathf.Min(clear, Mathf.Max(0f, hit.distance - 0.01f));
            }
            return clear;
        }

        public Vector2 Move(Vector2 delta)
        {
            if (delta.sqrMagnitude < 0.000001f) return Vector2.zero;
            Vector2 movement = delta.normalized * ClearDistance(delta.normalized, delta.magnitude);
            character.Body.position += movement;
            return movement;
        }
    }
}
