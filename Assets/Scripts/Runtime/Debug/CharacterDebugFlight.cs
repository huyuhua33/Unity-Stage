using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    // One session per character. Level progression owns the decision to enter/leave;
    // this object owns the temporary physics state and safe movement while flying.
    internal sealed class CharacterDebugFlight
    {
        private readonly PlatformerMotor motor;
        private readonly PlatformerInput input;
        private readonly Rigidbody2D body;
        private readonly BoxCollider2D capsule;
        private readonly ILevelBounds bounds;
        private readonly Vector2 capsuleSize;
        private readonly Collider2D[] overlaps = new Collider2D[1];
        private readonly List<RaycastHit2D> triggerHits = new();
        private ContactFilter2D solidFilter;
        private ContactFilter2D triggerFilter;

        public bool IsActive { get; private set; }

        public CharacterDebugFlight(PlatformerMotor motor, PlatformerInput input, ILevelBounds bounds)
        {
            this.motor = motor;
            this.input = input;
            this.bounds = bounds;
            body = motor.GetComponent<Rigidbody2D>();
            capsule = motor.GetComponent<BoxCollider2D>();
            Vector3 scale = motor.transform.lossyScale;
            capsuleSize = Vector2.Scale(capsule.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
            solidFilter.useTriggers = false;
            triggerFilter.useTriggers = true;
        }

        public bool TryStart()
        {
            if (IsActive || bounds == null)
                return false;

            IsActive = true;
            motor.Respawn(body.position);
            motor.enabled = false;
            body.simulated = false;
            return true;
        }

        public IReadOnlyList<RaycastHit2D> Advance(float seconds, float speed, float boostedSpeed)
        {
            float currentSpeed = input.SprintHeld ? boostedSpeed : speed;
            Vector2 direction = Vector2.ClampMagnitude(input.Direction, 1f);
            Vector2 position = bounds.ClampToLevel(
                body.position + direction * (currentSpeed * seconds), capsuleSize * 0.5f);
            Vector2 travel = position - body.position;
            triggerHits.Clear();
            if (travel != Vector2.zero)
            {
                // A non-simulated runner receives no trigger callbacks. Sweep its shape so fast flight also sees narrow checkpoints.
                Physics2D.BoxCast(Center, capsuleSize, body.rotation, travel.normalized, triggerFilter, triggerHits, travel.magnitude);
            }
            body.position = position;
            Transform actor = motor.transform;
            actor.position = new Vector3(position.x, position.y, actor.position.z);
            return triggerHits;
        }

        private Vector2 Center => body.position + (Vector2)motor.transform.TransformVector(capsule.offset);

        public bool CanStop()
        {
            // Leave a small tolerance so standing on a surface counts as clear.
            Vector2 size = Vector2.Max(capsuleSize - Vector2.one * 0.02f, Vector2.one * 0.01f);
            return Physics2D.OverlapBox(Center, size, body.rotation, solidFilter, overlaps) == 0;
        }

        public void Stop(Vector2 position)
        {
            if (!IsActive)
                return;

            IsActive = false;
            body.simulated = true;
            motor.Respawn(position);
            motor.enabled = true;
        }

        public bool TryStop()
        {
            if (!IsActive || !CanStop())
                return false;

            Stop(body.position);
            return true;
        }
    }
}
