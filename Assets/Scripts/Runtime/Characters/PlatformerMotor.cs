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
        [SerializeField, Min(0f)] private float moveSpeed = 5.78125f; // web 370 px/s at 64 px per unit
        [SerializeField, Min(0f)] private float acceleration = 50f; // web 3200 px/s²
        [SerializeField, Min(0f)] private float airAcceleration = 29.6875f; // web accelAir 1900 px/s²
        [SerializeField, Range(0f, 1f), Tooltip("Share of air acceleration that bleeds speed with no input (web airDrag).")]
        private float airDrag = 0.35f;
        [SerializeField, Min(0f), Tooltip("How fast speed above a run (a cart's push carried into a jump) fades in the air (web overDecel 500 px/s²).")]
        private float airOverspeedDecel = 7.8125f;
        [SerializeField, Tooltip("Web: standing with no input multiplies speed by 0.001 per second.")]
        private bool groundFriction = true;
        [SerializeField, Min(0f), Tooltip("Acceleration while steering on a slick surface.")]
        private float slickAcceleration = 6.5625f;
        [SerializeField, Min(0f), Tooltip("Deceleration when steering against a slide.")]
        private float slickBraking = 12.5f;

        [Header("Jump")]
        [SerializeField, Min(0f)] private float groundJumpSpeed = 10.3125f; // web 660 px/s; Rigidbody2D gravityScale 3.185525 = 2000 px/s²
        [SerializeField, Min(0f)] private float airJumpSpeed = 11.5f;
        [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
        [SerializeField, Min(0f)] private float jumpBuffer = 0.12f;

        // Web build (Celeste-style) jump feel; 1 / 0 would leave plain Rigidbody2D gravity untouched.
        [Header("Jump Feel")]
        [SerializeField, Range(0.1f, 1f), Tooltip("Gravity multiplier near the apex while jump is held (web 0.5).")]
        private float apexHang = 0.5f;
        [SerializeField, Min(0f), Tooltip("|vy| below which apex hang applies (web 110 px/s).")]
        private float apexSpeed = 1.71875f;
        [SerializeField, Min(1f), Tooltip("Gravity multiplier while a jump rises with the key released (web 2.4).")]
        private float releaseGravity = 2.4f;
        [SerializeField, Min(1f), Tooltip("Gravity multiplier while falling (web 1.5).")]
        private float fallGravity = 1.5f;
        [SerializeField, Min(0f), Tooltip("Terminal fall speed; 0 = uncapped (web 950 px/s).")]
        private float maxFallSpeed = 14.84375f;
        [SerializeField] private LayerMask groundLayers = 1;

        public bool IsGrounded => grounded.Value;
        internal float MoveSpeed => moveSpeed;
        public float Carry => carry;
        public IReadOnlyReactiveProperty<bool> Grounded => grounded;
        public Vector2 Velocity => body.linearVelocity;
        internal float AnimationHorizontalSpeed
        {
            get
            {
                if (!IsGrounded || !onMovingSurface || HasMotionControl) return Velocity.x;
                return input.Move == 0f ? 0f : Velocity.x - carry;
            }
        }
        public Vector2 Position => body.position;
        public IObservable<Unit> Jumped => jumped;
        public IObservable<Unit> AirJumped => airJumped;
        public event Action Respawned;
        public event Action MotionInterrupted;
        public bool HasMotionControl => motionOwner != null;
        public bool AirJumpEnabled { get; set; }
        public static bool UnlimitedJumps { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetJumpMode() => UnlimitedJumps = false;

        private readonly Subject<Unit> jumped = new();
        private readonly Subject<Unit> airJumped = new();
        private readonly List<ContactPoint2D> contacts = new(8);
        private readonly ReactiveProperty<bool> grounded = new();
        private readonly CompositeDisposable subscriptions = new();
        private Rigidbody2D body;
        private Collider2D shape;
        private readonly RaycastHit2D[] castHits = new RaycastHit2D[8];
        private readonly Collider2D[] feetHits = new Collider2D[8];
        private PlatformerInput input;
        private ContactFilter2D groundFilter;
        private bool airJumpAvailable = true;
        // jumpRising: the current rise came from our own jump, so releasing the key may cut it.
        // A fart, bounce or skill that pushes the body up is not a jump and keeps its full height.
        private bool jumpRising;
        private float carry;
        private bool onMovingSurface;
        private bool slideMomentum;
        private IBounceSurface bounceUnder;
        private float writtenVy;
        private double groundJumpUntil = double.NegativeInfinity;
        private double jumpRequestedUntil = double.NegativeInfinity;
        private object motionOwner;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            shape = GetComponent<Collider2D>();
            input = GetComponent<PlatformerInput>();
            groundFilter.SetLayerMask(groundLayers);
            groundFilter.useTriggers = false;
        }

        private void OnEnable() => input.JumpPressed.Subscribe(_ => QueueJump()).AddTo(subscriptions);

        private void OnDisable()
        {
            MotionInterrupted?.Invoke();
            motionOwner = null;
            slideMomentum = false;
            subscriptions.Clear();
            jumpRequestedUntil = double.NegativeInfinity;
            groundJumpUntil = double.NegativeInfinity;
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
            // Gravity only lowers vy between our writes; any rise means something else launched the body.
            if (velocity.y > writtenVy + 0.01f) jumpRising = false;
            bool hasGround = TryGetGround(out Vector2 surfaceVelocity, out bool hasSlickGround, out bool hasMovingSurface);
            // a body moving up fast (thrown by a sofa, a fart, a jump) is not standing on anything
            bool isGrounded = hasGround && velocity.y <= surfaceVelocity.y + (grounded.Value ? 1f : 0.1f);
            if (velocity.y <= 3f && motionOwner == null) bounceUnder = SofaUnderFeet(); // (3: a seam bump is not a bounce yet)
            if (bounceUnder != null && velocity.y <= 3f && motionOwner == null)
            {
                // Web sofa: thrown up on the step of landing; sideways speed is capped at a run, no friction.
                float gravity = Mathf.Abs(body.gravityScale * Physics2D.gravity.y);
                velocity.y = bounceUnder.BounceSpeed(Mathf.Max(0f, -writtenVy), gravity) + LaunchCompensation;
                velocity.x = Mathf.Clamp(velocity.x, -moveSpeed, moveSpeed);
                bounceUnder.OnBounced();
                isGrounded = false; jumpRising = false; carry = 0f;
                slideMomentum = false;
                groundJumpUntil = jumpRequestedUntil = double.NegativeInfinity;
            }
            if (!isGrounded)
                surfaceVelocity = Vector2.zero;
            onMovingSurface = isGrounded && hasMovingSurface;

            if (isGrounded)
            {
                airJumpAvailable = true;
                groundJumpUntil = now + coyoteTime;
            }

            if (motionOwner != null)
            {
                grounded.Value = isGrounded;
                jumpRequestedUntil = double.NegativeInfinity;
                jumpRising = false; writtenVy = float.PositiveInfinity;
                return;
            }

            // Web build horizontal model, in absolute speed: a belt or cart push carried into a jump counts as part
            // of the run, so holding its way keeps it and the extra speed fades slowly (overDecel) in the air.
            float dt = Time.fixedDeltaTime, move = input.Move, dir = Mathf.Sign(move) * (move != 0f ? 1f : 0f);
            // conveyors push while grounded and keep pushing through the jump (like Celeste's lift boost)
            if (isGrounded) carry = surfaceVelocity.x;
            float push = carry, vx = velocity.x;
            float top = moveSpeed + (push != 0f && Mathf.Sign(push) == dir ? Mathf.Abs(push) : 0f);
            bool slick = isGrounded && hasSlickGround;
            // Leaving the last slick contact keeps the slide until landing or steering in the air.
            if (isGrounded || move != 0f) slideMomentum = slick;
            if (!isGrounded && dir != 0f && Mathf.Sign(vx) == dir && Mathf.Abs(vx) > top)
                vx -= dir * Mathf.Min(Mathf.Abs(vx) - top, airOverspeedDecel * dt);
            else if (slick)
            {
                if (move != 0f)
                    vx = Mathf.MoveTowards(vx, move * moveSpeed, (move * vx < 0f ? slickBraking : slickAcceleration) * dt);
            }
            else if (!slideMomentum)
            {
                float accel = isGrounded ? acceleration : airAcceleration * (move != 0f || push != 0f ? 1f : airDrag);
                vx = Mathf.MoveTowards(vx, move * moveSpeed + push, accel * dt);
            }
            if (isGrounded && groundFriction && move == 0f && push == 0f && !slick) vx *= Mathf.Pow(0.001f, dt);
            velocity.x = vx;
            if (isGrounded && surfaceVelocity.y != 0f)
                velocity.y = surfaceVelocity.y;
            bool jumpedThisStep = false, airJumpedThisStep = false;
            if (now <= jumpRequestedUntil)
            {
                if (now <= groundJumpUntil)
                {
                    velocity.y = groundJumpSpeed + LaunchCompensation;
                    groundJumpUntil = double.NegativeInfinity;
                    jumpRequestedUntil = double.NegativeInfinity;
                    isGrounded = false;
                    slideMomentum = false;
                    jumpedThisStep = jumpRising = true;
                }
                else if (UnlimitedJumps || (AirJumpEnabled && airJumpAvailable))
                {
                    velocity.y = airJumpSpeed;
                    airJumpAvailable = false;
                    jumpRequestedUntil = double.NegativeInfinity;
                    slideMomentum = false;
                    airJumpedThisStep = jumpRising = true;
                }
            }

            if (!isGrounded)
            {
                float g = body.gravityScale * Physics2D.gravity.y * Time.fixedDeltaTime, vy = velocity.y;
                if (vy <= 0f) jumpRising = false;
                if (input.JumpHeld && Mathf.Abs(vy) < apexSpeed) velocity.y -= g * (1f - apexHang);
                else if (!input.JumpHeld && vy > 0f && jumpRising) velocity.y += g * (releaseGravity - 1f);
                if (vy < 0f) velocity.y += g * (fallGravity - 1f);
                if (maxFallSpeed > 0f && velocity.y < -maxFallSpeed) velocity.y = -maxFallSpeed;
            }
            else jumpRising = false;

            body.linearVelocity = velocity;
            writtenVy = velocity.y;
            grounded.Value = isGrounded;
            if (jumpedThisStep) jumped.OnNext(Unit.Default);
            if (airJumpedThisStep) airJumped.OnNext(Unit.Default);
        }

        // Web: any sofa under the feet throws him: the full width of the feet (the box's rounded corners included).
        private IBounceSurface SofaUnderFeet()
        {
            Bounds b = shape.bounds;
            int count = Physics2D.OverlapBox(new Vector2(b.center.x, b.min.y - 0.02f), new Vector2(b.size.x, 0.05f), 0f, groundFilter, feetHits);
            for (int i = 0; i < count; i++)
                if (feetHits[i].attachedRigidbody != body && feetHits[i].TryGetComponent(out IBounceSurface sofa)) return sofa;
            return null;
        }

        private bool TryGetGround(out Vector2 surfaceVelocity, out bool slick, out bool foundMovingSurface)
        {
            surfaceVelocity = Vector2.zero;
            foundMovingSurface = false;
            bool supported = false;
            bool slickUnderCenter = false, dryUnderCenter = false, touchingSlick = false;
            Bounds feet = shape.bounds;
            body.GetContacts(groundFilter, contacts);
            foreach (ContactPoint2D contact in contacts)
            {
                Collider2D ground = contact.collider.attachedRigidbody == body
                    ? contact.otherCollider
                    : contact.collider;
                if (contact.normal.y < 0.6f)
                    continue;

                // Web: a one-way ledge is ground only for feet at or above its top (landing from above),
                // never for a body still passing up through it.
                Bounds surfaceBounds = ground.bounds;
                if (ground.usedByEffector && feet.min.y < surfaceBounds.max.y - 0.05f)
                    continue;

                supported = true;
                bool underCenter = feet.center.x >= surfaceBounds.min.x && feet.center.x <= surfaceBounds.max.x;
                if (ground.TryGetComponent<SlickSurface2D>(out _))
                {
                    touchingSlick = true;
                    slickUnderCenter |= underCenter;
                }
                else
                    dryUnderCenter |= underCenter;
                if (!foundMovingSurface && ground.TryGetComponent(out IPlatformSurface surface))
                {
                    surfaceVelocity = surface.Velocity;
                    foundMovingSurface = true;
                }
                // A belt and its underlying floor can both support the same foot.
                // Keep searching so contact order cannot hide the belt's velocity.
            }

            // Follow the last slick contact past the edge, or give a dry tile underfoot its usual grip.
            slick = slickUnderCenter || (slideMomentum && touchingSlick && !dryUnderCenter);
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
            grounded.Value = false;
            // Web: a spawn or wake puts the feet on the floor. Settle the small authored gap (up to 0.12) at once.
            Physics2D.SyncTransforms();
            int count = shape.Cast(Vector2.down, groundFilter, castHits, 0.12f);
            float drop = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
                if (castHits[i].normal.y >= 0.6f && !(castHits[i].collider.usedByEffector && castHits[i].distance < 0.001f)) drop = Mathf.Min(drop, castHits[i].distance);
            if (drop > 0.001f && drop < 0.12f)
            {
                position.y -= drop - 0.005f;
                body.position = position;
                transform.position = new Vector3(position.x, position.y, transform.position.z);
            }
            airJumpAvailable = true;
            jumpRising = false; carry = 0f;
            slideMomentum = false;
            groundJumpUntil = double.NegativeInfinity;
            jumpRequestedUntil = double.NegativeInfinity;
        }

        // The web build steps at 240 Hz; at Unity's 50 Hz a launch loses about v·dt/2 of height to integration.
        // Adding half the extra step's gravity puts the apex where the web build has it.
        private float LaunchCompensation =>
            Mathf.Abs(body.gravityScale * Physics2D.gravity.y) * Mathf.Max(0f, Time.fixedDeltaTime - 1f / 240f) * 0.5f;

        // An upward push that is not a jump (a fart): releasing the jump key never cuts it short.
        public void Launch(float upwardSpeed)
        {
            Vector2 velocity = body.linearVelocity;
            velocity.y = Mathf.Max(velocity.y, upwardSpeed + LaunchCompensation);
            body.linearVelocity = velocity;
            writtenVy = velocity.y;
            jumpRising = false;
            slideMomentum = false;
            grounded.Value = false;
            jumpRequestedUntil = groundJumpUntil = double.NegativeInfinity;
        }

        public bool TryAcquireMotion(object owner)
        {
            if (owner == null || !isActiveAndEnabled || !body.simulated ||
                (motionOwner != null && !ReferenceEquals(motionOwner, owner))) return false;
            motionOwner = owner;
            slideMomentum = false;
            jumpRequestedUntil = groundJumpUntil = double.NegativeInfinity;
            return true;
        }

        public void ReleaseMotion(object owner)
        {
            if (!ReferenceEquals(motionOwner, owner)) return;
            motionOwner = null;
        }
    }
}
