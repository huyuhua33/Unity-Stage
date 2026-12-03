using UniRx;
using UnityEngine;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    // Presentation only: squash/stretch on the sprite (pivoting on the feet), jump and landing dust, and the player's footsteps. Never touches physics.
    [DefaultExecutionOrder(200), DisallowMultipleComponent, RequireComponent(typeof(PlatformerMotor))]
    public sealed class RunnerSquash : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField, Range(0f, 0.5f)] private float landSquash = 0.22f;
        [SerializeField, Range(0f, 0.5f)] private float jumpStretch = 0.14f;
        [SerializeField, Min(0.01f)] private float recoverSeconds = 0.14f;
        [SerializeField, Min(0f), Tooltip("Landings slower than this (units/s) get no squash or dust.")] private float softLanding = 5f;
        [SerializeField, Min(0f), Tooltip("Fall speed that gives the full squash.")] private float hardLanding = 14f;

        private static readonly Color Dust = new(0.86f, 0.80f, 0.70f, 0.75f);
        private PlatformerMotor motor;
        private Collider2D shape;
        private CharacterAbilityFx fx;
        private CharacterHazardResponse reaction;
        private PlatformerInput input;
        private float stepLeft;
        private int lastRunSign;
        private readonly CompositeDisposable subscriptions = new();
        private Vector3 homePos, homeScale;
        private Quaternion homeRotation = Quaternion.identity;
        private const float LeanDegrees = 5f;
        private float lean, airStretch;
        private float amount, left, fallSpeed; // amount > 0 squashes, < 0 stretches.

        public float CurrentAmount => left > 0f ? amount * (left / recoverSeconds) : 0f;

        private void Awake()
        {
            motor = GetComponent<PlatformerMotor>();
            shape = GetComponent<Collider2D>();
            fx = GetComponent<CharacterAbilityFx>();
            reaction = GetComponent<CharacterHazardResponse>();
            input = GetComponent<PlatformerInput>();
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
            if (visual != null && visual.transform != transform) { homePos = visual.transform.localPosition; homeScale = visual.transform.localScale; homeRotation = visual.transform.localRotation; }
            else visual = null; // Scaling the root would scale the collider.
        }

        private void OnEnable()
        {
            if (visual == null) return;
            motor.Jumped.Subscribe(_ => OnJump()).AddTo(subscriptions);
            motor.Grounded.Skip(1).Where(g => g).Subscribe(_ => OnLand()).AddTo(subscriptions);
            motor.Respawned += OnRespawn;
        }

        private void OnDisable()
        {
            subscriptions.Clear();
            motor.Respawned -= OnRespawn;
            Clear(); Apply(0f); lean = airStretch = 0f; if (visual != null) visual.transform.localRotation = homeRotation;
        }

        private void Clear() { left = 0f; fallSpeed = 0f; }
        // Respawn pops in: a quick stretch and a puff, so the eye finds the runner at once.
        private void OnRespawn()
        {
            Clear();
            if (Time.timeSinceLevelLoad < 0.5f) return;
            amount = -0.2f; left = recoverSeconds;
            Puff(6, 1.1f);
        }

        private Vector2 Feet => shape != null ? new Vector2(shape.bounds.center.x, shape.bounds.min.y) : motor.Position;

        private void OnJump()
        {
            amount = -jumpStretch; left = recoverSeconds;
            Puff(4, 0.6f);
        }

        private void OnLand()
        {
            float k = Mathf.InverseLerp(softLanding, hardLanding, fallSpeed);
            fallSpeed = 0f;
            if (k <= 0f) return;
            amount = landSquash * Mathf.Lerp(0.35f, 1f, k); left = recoverSeconds;
            Puff(Mathf.RoundToInt(Mathf.Lerp(4f, 10f, k)), Mathf.Lerp(0.8f, 1.6f, k));
            if (k > 0.35f && input != null && input.isActiveAndEnabled) GameFeel.Rumble(0.5f * k, 0.2f * k, 0.09f);
            if (k > 0.7f && input != null && input.isActiveAndEnabled) GameFeel.Shake(0.05f * k, 0.1f); // a heavy landing has weight
        }

        private void Puff(int count, float speed)
        {
            if (fx == null) return;
            fx.PlayDust(Feet, count, speed, Dust);
        }

        private void FixedUpdate()
        {
            if (!motor.IsGrounded) fallSpeed = Mathf.Max(fallSpeed, -motor.Velocity.y);
        }

        // Only the player walks audibly; NPC runners share this prefab but have no active input.
        private void Update()
        {
            // Skid: a puff when the runner reverses at speed on the ground.
            float sx = motor.Velocity.x;
            if (motor.IsGrounded && Mathf.Abs(sx) > 2.5f)
            {
                int sign = sx > 0f ? 1 : -1;
                if (lastRunSign != 0 && sign != lastRunSign) Puff(4, 1.1f);
                lastRunSign = sign;
            }
            else if (!motor.IsGrounded) lastRunSign = 0;
            float vx = Mathf.Abs(motor.Velocity.x);
            bool walking = input != null && input.isActiveAndEnabled && motor.IsGrounded && vx > 1.5f && (reaction == null || !reaction.IsReacting);
            if (!walking) { stepLeft = 0.08f; return; }
            stepLeft -= Time.deltaTime;
            if (stepLeft > 0f) return;
            GameSfx.Play("step");
            stepLeft = Mathf.Clamp(1.75f / vx, 0.24f, 0.4f);
        }

        private void LateUpdate()
        {
            if (visual == null) return;
            if (reaction != null && reaction.IsReacting) left = 0f;
            if (left > 0f) left = Mathf.Max(0f, left - Time.deltaTime);
            bool busy = reaction != null && reaction.IsReacting;
            // Falling or rising fast stretches a little; running leans into the run. Both ease in and out.
            float air = !busy && !motor.IsGrounded && left <= 0f ? -0.08f * Mathf.Clamp01((Mathf.Abs(motor.Velocity.y) - 4f) / 12f) : 0f;
            airStretch = Mathf.MoveTowards(airStretch, GameFeel.ReducedMotion ? 0f : air, Time.deltaTime * 0.8f);
            float want = !busy && motor.IsGrounded && !GameFeel.ReducedMotion ? -LeanDegrees * Mathf.Clamp(motor.Velocity.x / 5.8f, -1f, 1f) : 0f;
            lean = Mathf.MoveTowards(lean, want, Time.deltaTime * 60f);
            Apply(left > 0f ? CurrentAmount : airStretch);
            visual.transform.localRotation = homeRotation * Quaternion.Euler(0f, 0f, lean);
        }

        private void Apply(float a)
        {
            if (visual == null) return;
            float sy = 1f - a, sx = 1f + a * 0.8f;
            Transform t = visual.transform;
            t.localScale = new Vector3(homeScale.x * sx, homeScale.y * sy, homeScale.z);
            // Keep the sprite's bottom edge where it was, so squashing never lifts the feet off the ground.
            float bottom = visual.sprite != null ? visual.sprite.bounds.min.y : 0f;
            t.localPosition = homePos + Vector3.up * (bottom * homeScale.y * (1f - sy));
        }
    }
}
