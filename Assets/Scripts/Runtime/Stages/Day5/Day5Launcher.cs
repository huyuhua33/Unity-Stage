using System.Collections;
using System.Collections.Generic;
using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    // Day 4 (web) throw, at 64 px per unit: hitting a tier-2 body freezes 0.1 s at 5% time, then flies 1150 px/s in the
    // held direction; 40% gravity for 0.35 s, 900 px/s² air steering, the ground dash slows by 1700 px/s².
    // While thrown he smashes boards and glass and nothing hurts him except electricity (the third rail) and falling.
    // Runs after PlatformerMotor and overwrites its velocity while thrown, instead of taking motion control, so J (leave a
    // body) and K (fart) still work mid-flight as in the web build.
    [DisallowMultipleComponent, DefaultExecutionOrder(100), RequireComponent(typeof(PlatformerMotor), typeof(CharacterAbilityController))]
    public sealed class Day5Launcher : MonoBehaviour
    {
        public const float Speed = 1150f / 64f, LowGravity = 0.4f, LowTime = 0.35f, StopTime = 0.1f, StopScale = 0.05f,
            Cool = 0.5f, Steer = 900f / 64f, DashDrag = 1700f / 64f;
        private PlatformerMotor motor;
        private PlatformerInput input;
        private CharacterAbilityController actor;
        private Rigidbody2D body;
        private float gravityScale, t, lastSmash = -1f;
        private Vector2 velocity;
        private bool dash;
        private int step;
        private readonly System.Text.StringBuilder path = new();
        private Coroutine stopping;
        private float scaleBeforeStop = 1f;
        private readonly List<RaycastHit2D> hits = new();
        private readonly List<Collider2D> overlaps = new();
        private ContactFilter2D everything;
        public Collider2D Shape { get; private set; }
        public bool Launched { get; private set; }
        public bool Stopped => stopping != null;
        public bool Shielded => Launched || Stopped;

        private void Awake()
        {
            motor = GetComponent<PlatformerMotor>(); input = GetComponent<PlatformerInput>();
            actor = GetComponent<CharacterAbilityController>(); body = GetComponent<Rigidbody2D>(); Shape = GetComponent<Collider2D>();
            gravityScale = body.gravityScale; everything.useTriggers = true; everything.NoFilter(); everything.useTriggers = true;
        }
        private void OnEnable()
        {
            motor.Respawned += OnRespawned; actor.GradeChanged += OnGrade;
            LevelProgressController.HazardShield = kind => Shielded && kind is not (CharacterHazardKind.Electricity or CharacterHazardKind.Fall or CharacterHazardKind.Train);
        }
        private void OnDisable()
        {
            motor.Respawned -= OnRespawned; actor.GradeChanged -= OnGrade;
            LevelProgressController.HazardShield = null; End(); CancelStop();
        }
        private int lastGrade;
        private void OnGrade(int grade) { if (grade < lastGrade && Launched) End(); lastGrade = grade; } // a fart ends the flight
        private void OnRespawned() { CancelStop(); End(); Day5Breakable.RestoreAll(); }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            ClampLeft();
            StoryBreak();
            if (Launched) Fly(dt);
            if (Stopped) { body.linearVelocity = Vector2.up * Lift(dt); return; }
            if (!motor.isActiveAndEnabled) return;
            Bounds pb = Shape.bounds;
            pb.min -= new Vector3(0f, 0.1f, 0f); // standing on a body's lid (a contact gap above its box) counts as touching it
            float dir = Mathf.Abs(input.Move) > 0.2f && !(Day5Pilot.Braking && Autopilot.Instance != null && Autopilot.Instance.Active) ? Mathf.Sign(input.Move) : 0f; // the pilot braking is not running into it
            foreach (var b in Day5ThrowBody.Active.ToArray())
            {
                if (b.cool > 0f) b.cool -= dt;
                Bounds bb = b.Bounds;
                bool touching = pb.Intersects(bb);
                float push = Launched ? velocity.x : dir; // a belt carrying him along is not running into it
                bool landed = !b.touching && pb.min.y + 0.1f >= bb.max.y - 3f / 64f; // feet at or above the lid (web: within 3 px)
                bool into = landed || push * (bb.center.x - pb.center.x) > 0f || (b.fresh && push != 0f);
                if (!touching) b.fresh = false;
                b.touching = touching;
                if (touching && into && b.cool <= 0f && (!Launched || t > 0.2f))
                {
                    // Web: dropped onto it, he is on the lid when he is thrown (not still in the contact gap above it).
                    float gap = Shape.bounds.min.y - bb.max.y;
                    if (landed && gap > 0f) body.position += Vector2.down * gap;
                    End(); stopping = StartCoroutine(Stop(b)); return;
                }
            }
        }

        private IEnumerator Stop(Day5ThrowBody from)
        {
            body.linearVelocity = Vector2.zero;
            scaleBeforeStop = GameFeel.HitStopping ? GameFeel.ScaleBeforeHitStop : Time.timeScale; // never remember a hit-stop's 0
            Time.timeScale = StopScale;
            float remaining = StopTime;
            // At least 3 frames: one slow frame (a hitch, a frame capture) used to eat the whole freeze, and the throw then
            // read the aim before the keys held during the freeze had arrived (P took the default aim and died in 4-7).
            int frames = 0;
            while (remaining > 0f || frames < 3)
            {
                yield return null;
                if (!SimpleGameMenu.BlocksGameplayInput && Time.timeScale > 0f)
                { remaining -= Time.unscaledDeltaTime; frames++; }
            }
            SimpleGameMenu.RestoreSlowMotion(StopScale, scaleBeforeStop);
            stopping = null;
            Launch(from);
        }
        private void CancelStop()
        {
            if (stopping == null) return;
            StopCoroutine(stopping); stopping = null;
            SimpleGameMenu.RestoreSlowMotion(StopScale, scaleBeforeStop);
        }

        // Web Day 4 has no way back: x never goes left of half a body from the room's left edge.
        private Day3Route route;
        private void ClampLeft()
        {
            if (route == null && !TryGetComponent(out route) || route.CurrentRoomSpawn == null) return;
            float min = route.CurrentRoomSpawn.parent.position.x + Shape.bounds.extents.x;
            if (body.position.x >= min) return;
            body.position = new Vector2(min, body.position.y);
            if (body.linearVelocity.x < 0f) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
            if (velocity.x < 0f) velocity.x = 0f;
        }

        // 企劃：4-15 和 4-16 之間有一段劇情「三十年」（Unity 還沒做），所以衝出 4-15 的拋射不該帶進 4-16。
        // 沒有這段時，4-15 破板用的地面衝刺會衝過 4-16 入口的小月台，直接掉上第三軌。劇情房做好後這段可以拿掉。
        private string lastRoom;
        private void StoryBreak()
        {
            if (route == null) return;
            string now = route.CurrentRoom;
            if (now == lastRoom) return;
            bool afterStory = lastRoom == "L4-15" && now == "L4-16";
            lastRoom = now;
            if (!afterStory || !Launched) return;
            End();
            Vector2 v = body.linearVelocity;
            body.linearVelocity = new Vector2(Mathf.Clamp(v.x, -motor.MoveSpeed, motor.MoveSpeed), Mathf.Min(v.y, 0f));
        }

        // Nothing held: forward and up. Side: low and long. Up: nearly straight up. Up+side: 45°. Down: ground dash.
        public static Vector2 Aim(Vector2 held, int face)
        {
            float dx = Mathf.Abs(held.x) > 0.2f ? Mathf.Sign(held.x) : 0f, f = dx != 0f ? dx : face;
            bool up = held.y > 0.5f, down = held.y < -0.5f;
            Vector2 d = down ? new(f, 0.06f) : up && dx != 0f ? new(dx, 1f) : up ? new(f * 0.28f, 1f) : dx != 0f ? new(dx, 0.38f) : new(f, 0.75f);
            return d.normalized;
        }
        private void Launch(Day5ThrowBody from)
        {
            if (from != null) from.cool = Cool;
            Vector2 d = Aim(input.Direction, actor.Facing);
            velocity = d * Speed; dash = d.y < 0.1f; t = 0f; Launched = true;
            Day5Pilot.Note($"launch held{input.Direction} aim({d.x:F2},{d.y:F2})");
            body.position += Vector2.up * (2f / 64f); body.linearVelocity = velocity;
            GameFeel.Shake(0.22f, 0.25f); GameSfx.Play("launch"); GameFeel.Pulse(0.6f, 0.06f, new Color(0.6f, 0.35f, 0.1f), 0.25f); GameFeel.ZoomPunch(0.045f, 0.35f);
            actor.RequestFx(AbilityFxCues.Teleport, body.position, d);
        }
        private void Fly(float dt)
        {
            t += dt;
            float g = Mathf.Abs(Physics2D.gravity.y * gravityScale) * (t < LowTime ? LowGravity : 1f); // the runner's own gravity (Awake)
            velocity.y -= g * dt;
            // Web: a little air control while airborne, a ground dash included (none while it slides on the ground).
            if (!motor.IsGrounded && Mathf.Abs(input.Move) > 0.2f) velocity.x += Mathf.Sign(input.Move) * Steer * dt;
            if (motor.IsGrounded && t > 0.12f)
            {
                if (dash && Mathf.Abs(velocity.x) > motor.MoveSpeed) velocity.x -= Mathf.Sign(velocity.x) * DashDrag * dt;
                else { End(); return; }
                if (velocity.y < 0f) velocity.y = 0f;
            }
            Smash(dt);
            if (Day5Pilot.Trace && (step++ % 4 == 0)) path.Append($" t{t:F2}({body.position.x:F2},{body.position.y:F2} v{velocity.x:F1},{velocity.y:F1}{(motor.HasMotionControl ? "" : " FREE")})");
            body.linearVelocity = velocity + Vector2.up * Lift(dt);
        }
        // The rigidbody keeps its normal gravity (a skill used mid-flight saves and restores gravityScale); cancel what the
        // physics step will add so the flight follows its own gravity.
        private float Lift(float dt) => Mathf.Abs(Physics2D.gravity.y * body.gravityScale) * dt;
        // Boards and glass in the path break before the physics step would stop him.
        private void Smash(float dt)
        {
            Vector2 step = velocity * dt;
            int n = 0;
            if (Shape.Cast(step.normalized, everything, hits, step.magnitude + 0.08f) > 0)
                foreach (var h in hits) n += Hit(h.collider);
            overlaps.Clear();
            Physics2D.OverlapBox(Shape.bounds.center, Shape.bounds.size, 0f, everything, overlaps);
            foreach (var c in overlaps) n += Hit(c);
            if (n == 0) return;
            velocity.x *= 0.96f; GameFeel.Shake(0.16f, 0.2f); GameSfx.Play("break");
            if (Time.time - lastSmash > 0.2f) GameFeel.HitStop(0.03f); // one freeze per burst
            lastSmash = Time.time;
        }
        private int Hit(Collider2D c)
        {
            if (c != null && c.GetComponent<Day5Bin>() is Day5Bin bin && bin.Monster) // web: a flight throws a bin monster away
            {
                bin.Knock(Mathf.Sign(velocity.x == 0f ? 1f : velocity.x) * 650f, -700f);
                return 1;
            }
            if (c != null && c.GetComponentInParent<Day3Patrol>() is Day3Patrol patrol && patrol.isActiveAndEnabled) // web: chairs and guards in the way are thrown
            {
                patrol.gameObject.SetActive(false);
                actor.RequestFx(AbilityFxCues.BreakChips, c.ClosestPoint(Shape.bounds.center), velocity.normalized);
                return 2;
            }
            var b = c != null ? c.GetComponentInParent<Day5Breakable>() : null;
            if (b == null || b.Broken) return 0;
            Vector2 contact = c.ClosestPoint(Shape.bounds.center);
            b.Break();
            actor.RequestFx(AbilityFxCues.BreakChips, contact, velocity.normalized);
            return 1;
        }
        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!Launched || collision.collider.usedByEffector) return; // one-way ledges and bodies never stop a throw from below
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector2 n = collision.GetContact(i).normal;
                if (Mathf.Abs(n.x) > 0.6f && n.x * velocity.x < 0f) { velocity.x *= -0.3f; GameFeel.Shake(0.1f, 0.15f); } // thrown into a wall: bounce off it
                else if (n.y < -0.6f && velocity.y > 0f) velocity.y = 0f;
            }
        }
        public void End()
        {
            if (!Launched) return;
            Launched = false;
            Day5Pilot.Note($"flight end t{t:F2} at ({body.position.x:F2},{body.position.y:F2}){(Day5Pilot.Trace ? path.ToString() : "")}"); path.Clear(); step = 0;
        }
    }
}
