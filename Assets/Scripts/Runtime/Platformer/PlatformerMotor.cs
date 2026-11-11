using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D), typeof(PlatformerInput))]
    public sealed class PlatformerMotor : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField, Min(0f)] private float moveSpeed = 6f;
        [SerializeField, Min(0f)] private float acceleration = 80f;

        [Header("Jump")]
        [SerializeField, Min(0f)] private float groundJumpSpeed = 12f;
        [SerializeField, Min(0f)] private float airJumpSpeed = 11.5f;
        [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
        [SerializeField, Min(0f)] private float jumpBuffer = 0.12f;
        [SerializeField] private LayerMask groundLayers = 1;

        public bool IsGrounded { get; private set; }
        public Vector2 Velocity => body.linearVelocity;
        public Vector2 Position => body.position;

        private readonly List<ContactPoint2D> contacts = new(8);
        private Rigidbody2D body;
        private PlatformerInput input;
        private ContactFilter2D groundFilter;
        private Vector2 previousSurfaceVelocity;
        private bool airJumpAvailable = true;
        private double groundJumpUntil = double.NegativeInfinity;
        private double jumpRequestedUntil = double.NegativeInfinity;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            input = GetComponent<PlatformerInput>();
            groundFilter.SetLayerMask(groundLayers);
            groundFilter.useTriggers = false;
        }

        private void OnEnable() => input.JumpPressed += QueueJump;

        private void OnDisable()
        {
            input.JumpPressed -= QueueJump;
            jumpRequestedUntil = double.NegativeInfinity;
            groundJumpUntil = double.NegativeInfinity;
            previousSurfaceVelocity = Vector2.zero;
        }

        private void QueueJump()
        {
            // Always carry the press to at least the next physics step.
            jumpRequestedUntil = Time.timeAsDouble + Mathf.Max(jumpBuffer, Time.fixedDeltaTime);
        }

        private void FixedUpdate()
        {
            double now = Time.fixedTimeAsDouble;
            Vector2 velocity = body.linearVelocity;
            bool hasGround = TryGetGroundVelocity(out Vector2 surfaceVelocity);
            IsGrounded = hasGround && (IsGrounded || velocity.y <= surfaceVelocity.y + 0.1f);
            if (!IsGrounded)
                surfaceVelocity = Vector2.zero;

            if (IsGrounded)
            {
                airJumpAvailable = true;
                groundJumpUntil = now + coyoteTime;
            }

            velocity.x = Mathf.MoveTowards(
                velocity.x - previousSurfaceVelocity.x, input.Move * moveSpeed,
                acceleration * Time.fixedDeltaTime) + surfaceVelocity.x;
            if (IsGrounded && surfaceVelocity.y != 0f)
                velocity.y = surfaceVelocity.y;
            if (now <= jumpRequestedUntil)
            {
                if (now <= groundJumpUntil)
                {
                    velocity.y = groundJumpSpeed;
                    groundJumpUntil = double.NegativeInfinity;
                    jumpRequestedUntil = double.NegativeInfinity;
                    IsGrounded = false;
                }
                else if (airJumpAvailable)
                {
                    velocity.y = airJumpSpeed;
                    airJumpAvailable = false;
                    jumpRequestedUntil = double.NegativeInfinity;
                }
            }

            body.linearVelocity = velocity;
            previousSurfaceVelocity = surfaceVelocity;
        }

        private bool TryGetGroundVelocity(out Vector2 surfaceVelocity)
        {
            surfaceVelocity = Vector2.zero;
            body.GetContacts(groundFilter, contacts);
            foreach (ContactPoint2D contact in contacts)
            {
                if (contact.normal.y < 0.6f)
                    continue;

                Collider2D ground = contact.collider.attachedRigidbody == body
                    ? contact.otherCollider
                    : contact.collider;
                if (ground.TryGetComponent(out PlatformSurface2D surface))
                    surfaceVelocity = surface.Velocity;
                return true;
            }

            return false;
        }

        public void Respawn(Vector2 position)
        {
            body.position = position;
            body.linearVelocity = Vector2.zero;
            previousSurfaceVelocity = Vector2.zero;
            IsGrounded = false;
            airJumpAvailable = true;
            groundJumpUntil = double.NegativeInfinity;
            jumpRequestedUntil = double.NegativeInfinity;
        }
    }
}
