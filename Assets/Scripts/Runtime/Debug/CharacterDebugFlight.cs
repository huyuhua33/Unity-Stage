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
        private readonly CapsuleCollider2D capsule;
        private readonly ILevelBounds bounds;
        private readonly Vector2 capsuleSize;
        private readonly Collider2D[] overlaps = new Collider2D[1];
        private ContactFilter2D solidFilter;

        public bool IsActive { get; private set; }

        public CharacterDebugFlight(PlatformerMotor motor, PlatformerInput input, ILevelBounds bounds)
        {
            this.motor = motor;
            this.input = input;
            this.bounds = bounds;
            body = motor.GetComponent<Rigidbody2D>();
            capsule = motor.GetComponent<CapsuleCollider2D>();
            Vector3 scale = motor.transform.lossyScale;
            capsuleSize = Vector2.Scale(capsule.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
            solidFilter.useTriggers = false;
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

        public void Advance(float seconds, float speed, float boostedSpeed)
        {
            if (!IsActive)
                return;

            float currentSpeed = input.SprintHeld ? boostedSpeed : speed;
            Vector2 direction = Vector2.ClampMagnitude(input.Direction, 1f);
            Vector2 position = bounds.ClampToLevel(
                body.position + direction * (currentSpeed * seconds), capsuleSize * 0.5f);
            body.position = position;
            Transform actor = motor.transform;
            actor.position = new Vector3(position.x, position.y, actor.position.z);
        }

        public bool CanStop()
        {
            Vector2 center = body.position + (Vector2)motor.transform.TransformVector(capsule.offset);
            // Leave a small tolerance so standing on a surface counts as clear.
            Vector2 size = Vector2.Max(capsuleSize - Vector2.one * 0.02f, Vector2.one * 0.01f);
            return Physics2D.OverlapCapsule(center, size, capsule.direction, body.rotation,
                solidFilter, overlaps) == 0;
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
