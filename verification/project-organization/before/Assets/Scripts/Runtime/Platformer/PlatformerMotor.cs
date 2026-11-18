using System;
using System.Collections.Generic;
using UniRx;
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

        public bool IsGrounded => grounded.Value;
        public IReadOnlyReactiveProperty<bool> Grounded => grounded;
        public Vector2 Velocity => body.linearVelocity;
        public Vector2 Position => body.position;
        public IObservable<Unit> Jumped => jumped;
        public IObservable<Unit> AirJumped => airJumped;
        public event Action Respawned;
        public event Action MotionInterrupted;
        public bool HasMotionControl => motionOwner != null;
        public bool AirJumpEnabled { get; set; } = true;

        private readonly Subject<Unit> jumped = new();
        private readonly Subject<Unit> airJumped = new();
        private readonly List<ContactPoint2D> contacts = new(8);
        private readonly ReactiveProperty<bool> grounded = new();
        private readonly CompositeDisposable subscriptions = new();
        private Rigidbody2D body;
        private PlatformerInput input;
        private ContactFilter2D groundFilter;
        private Vector2 previousSurfaceVelocity;
        private bool airJumpAvailable = true;
        private double groundJumpUntil = double.NegativeInfinity;
        private double jumpRequestedUntil = double.NegativeInfinity;
        private object motionOwner;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            input = GetComponent<PlatformerInput>();
            groundFilter.SetLayerMask(groundLayers);
            groundFilter.useTriggers = false;
        }

        private void OnEnable() => input.JumpPressed.Subscribe(_ => QueueJump()).AddTo(subscriptions);

        private void OnDisable()
        {
            MotionInterrupted?.Invoke();
            motionOwner = null;
            subscriptions.Clear();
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
            bool isGrounded = hasGround && (grounded.Value || velocity.y <= surfaceVelocity.y + 0.1f);
            if (!isGrounded)
                surfaceVelocity = Vector2.zero;

            if (isGrounded)
            {
                airJumpAvailable = true;
                groundJumpUntil = now + coyoteTime;
            }

            if (motionOwner != null)
            {
                grounded.Value = isGrounded;
                jumpRequestedUntil = double.NegativeInfinity;
                previousSurfaceVelocity = Vector2.zero;
                return;
            }

            velocity.x = Mathf.MoveTowards(
                velocity.x - previousSurfaceVelocity.x, input.Move * moveSpeed,
                acceleration * Time.fixedDeltaTime) + surfaceVelocity.x;
            if (isGrounded && surfaceVelocity.y != 0f)
                velocity.y = surfaceVelocity.y;
            bool jumpedThisStep = false, airJumpedThisStep = false;
            if (now <= jumpRequestedUntil)
            {
                if (now <= groundJumpUntil)
                {
                    velocity.y = groundJumpSpeed;
                    groundJumpUntil = double.NegativeInfinity;
                    jumpRequestedUntil = double.NegativeInfinity;
                    isGrounded = false;
                    jumpedThisStep = true;
                }
                else if (AirJumpEnabled && airJumpAvailable)
                {
                    velocity.y = airJumpSpeed;
                    airJumpAvailable = false;
                    jumpRequestedUntil = double.NegativeInfinity;
                    airJumpedThisStep = true;
                }
            }

            body.linearVelocity = velocity;
            previousSurfaceVelocity = surfaceVelocity;
            grounded.Value = isGrounded;
            if (jumpedThisStep) jumped.OnNext(Unit.Default);
            if (airJumpedThisStep) airJumped.OnNext(Unit.Default);
        }

        private bool TryGetGroundVelocity(out Vector2 surfaceVelocity)
        {
            surfaceVelocity = Vector2.zero;
            bool supported = false;
            body.GetContacts(groundFilter, contacts);
            foreach (ContactPoint2D contact in contacts)
            {
                if (contact.normal.y < 0.6f)
                    continue;

                supported = true;

                Collider2D ground = contact.collider.attachedRigidbody == body
                    ? contact.otherCollider
                    : contact.collider;
                if (ground.TryGetComponent(out IPlatformSurface surface))
                {
                    surfaceVelocity = surface.Velocity;
                    return true;
                }
                // A belt and its underlying floor can both support the same foot.
                // Keep searching so contact order cannot hide the belt's velocity.
            }

            return supported;
        }

        public void Respawn(Vector2 position)
        {
            Respawned?.Invoke();
            Relocate(position);
        }

        // Room transitions and Day3's bottle warp preserve the character's abilities and world timer.
        public void Relocate(Vector2 position)
        {
            body.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            body.linearVelocity = Vector2.zero;
            previousSurfaceVelocity = Vector2.zero;
            grounded.Value = false;
            airJumpAvailable = true;
            groundJumpUntil = double.NegativeInfinity;
            jumpRequestedUntil = double.NegativeInfinity;
        }

        public bool TryAcquireMotion(object owner)
        {
            if (owner == null || !isActiveAndEnabled || !body.simulated ||
                (motionOwner != null && !ReferenceEquals(motionOwner, owner))) return false;
            motionOwner = owner;
            jumpRequestedUntil = groundJumpUntil = double.NegativeInfinity;
            return true;
        }

        public void ReleaseMotion(object owner)
        {
            if (!ReferenceEquals(motionOwner, owner)) return;
            motionOwner = null;
            previousSurfaceVelocity = Vector2.zero;
        }
    }
}
