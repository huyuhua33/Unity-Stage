using System.Collections.Generic;
using UnityEngine;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterAbilityController))]
    public sealed class Day3BodyController : MonoBehaviour
    {
        private const int PlacementSteps = 10;
        private const float PlacementStep = Day3Room.TileSize / PlacementSteps;

        [SerializeField] private GameObject bodyPrefab;
        [SerializeField, Tooltip("Day5: at 2 or more bottles J leaves this tier-2 body instead (costs 2). Empty on Day3/Day4.")]
        private GameObject throwBodyPrefab;
        // spent: every bottle this body cost (both for a tier-2 body); all come back when it is recalled.
        private readonly List<(Day3AnchorBottle bottle, Day3AnchorBottle[] spent, GameObject plank)> bodies = new();
        private readonly List<Day3AnchorBottle> anchors = new();
        private readonly Collider2D[] placementHits = new Collider2D[32];
        private readonly ContactFilter2D placementFilter = new() { useTriggers = false };
        private CharacterAbilityController actor;
        private bool placing;
        private bool sampledFeet;
        private float previousFeet;
        private bool wasAscending;
        internal FirstBodyLesson Lesson { get; set; }
        private readonly RaycastHit2D[] headroom = new RaycastHit2D[16];
        internal Transform RecallTarget => actor.Grade == 0 && bodies.Count > 0 && bodies[^1].plank != null
            ? bodies[^1].plank.transform : null;
        // Day5 (web Day 4): bodies are platforms you land on from above only, so warping back into one leaves you standing
        // where you are; the body only carries you once you have stepped off it and come back down.
        private readonly List<Collider2D> passing = new();
        private Day3AnchorBottle LatestAnchor => anchors.Count == 0 ? null : anchors[^1];
        public bool HasAnchor => LatestAnchor != null && !LatestAnchor.HoldsBody;
        public int BodyCount => bodies.Count;
        private Vector2 DesiredBodyPosition => new(actor.Body.position.x, actor.Shape.bounds.min.y + 0.17f);

        internal bool HasBodyNear(Vector2 markerFeet)
        {
            Vector2 center = markerFeet + Vector2.up * 0.17f;
            foreach (var entry in bodies)
            {
                Vector2 delta = (Vector2)entry.plank.transform.position - center;
                if (Mathf.Abs(delta.x) <= 0.75f && Mathf.Abs(delta.y) <= 0.3f) return true;
            }
            return false;
        }

        private void Awake() => actor = GetComponent<CharacterAbilityController>();
        private void OnEnable()
        {
            actor.RuntimeReset += ResetBodies;
            actor.GradeChanged += TrimAnchors;
        }
        private void OnDisable()
        {
            actor.RuntimeReset -= ResetBodies;
            actor.GradeChanged -= TrimAnchors;
            ResetBodies();
        }

        public void SetAnchor(Day3AnchorBottle bottle)
        {
            anchors.Remove(bottle);
            anchors.Add(bottle);
        }

        private void TrimAnchors(int bottles)
        {
            if (anchors.Count <= bottles) return;
            // A grade lost outside body placement is a fart: those bottles respawn later.
            if (!placing)
                for (int i = bottles; i < anchors.Count; i++) anchors[i].RespawnLater(actor.Shape);
            anchors.RemoveRange(bottles, anchors.Count - bottles);
        }

        public bool UseBody()
        {
            if (actor.Grade == 0) return RecallLast();
            if (!HasAnchor || bodyPrefab == null) return false;
            if (Lesson != null && Lesson.WantsJumpFirst) return false;
            Day3AnchorBottle bottle = LatestAnchor;
            int leftAt = actor.Grade; // the body keeps the colour Jimmy had when he left it
            bool thrower = throwBodyPrefab != null && actor.Grade >= 2;
            GameObject prefab = thrower ? throwBodyPrefab : bodyPrefab;
            Vector2 from = actor.Body.position;
            Vector2 position = DesiredBodyPosition;
            // Metro routes rely on being able to leave bodies in tight spaces during throw combos.
            if (throwBodyPrefab == null && !TryFindBodyPosition(prefab, position, out position)) return false;

            int nextGrade = actor.Grade - (thrower ? 2 : 1);
            int remainingAnchors = Mathf.Min(nextGrade, anchors.Count);
            var spent = anchors.GetRange(remainingAnchors, anchors.Count - remainingAnchors).ToArray();
            placing = true;
            bool set = actor.TrySetGrade(nextGrade);
            placing = false;
            if (!set) return false;
            foreach (var b in spent) { anchors.Remove(b); b.HoldBody(); }
            GameObject plank = Instantiate(prefab, position, Quaternion.identity);
            // A body remains level in the air, even when it was placed from a moving cart.
            Vector3 scale = plank.transform.localScale;
            scale.x = Mathf.Abs(scale.x) * actor.Facing;
            plank.transform.localScale = scale;
            ApplyShadowArt(plank, leftAt);
            bodies.Add((bottle, spent, plank));
            if (Lesson != null) Lesson.Placed(plank.GetComponent<BoxCollider2D>());
            Warp(bottle.WakePosition, from);
            PassThroughOverlaps();
            actor.RequestFx(AbilityFxCues.BodyLeave, from, Vector2.zero);
            return true;
        }

        // Art (Jimmy 2026-12-04): a left body is the 醉影, the last Fall frame. Normal colours give a blue 醉影,
        // teal and purple give a lighter shade of their own colour. Visual only: placement still measures the prefab.
        private const string ShadowFrame = "fall_8";
        private static readonly Vector3 ShadowScale = Vector3.one * 0.46666667f; // Day5 Throw Body's fit to the 1.31 × 0.34 plank
        private const float ShadowY = -0.17f;

        private void ApplyShadowArt(GameObject plank, int grade)
        {
            var palette = actor.GetComponentInChildren<RunnerPalette>();
            Sprite art = palette != null ? palette.Find(ShadowFrame, grade) : null;
            var visual = plank.GetComponentInChildren<SpriteRenderer>();
            if (art == null || visual == null) return;
            visual.sprite = art;
            visual.color = Color.white;
            visual.transform.localScale = ShadowScale;
            visual.transform.localPosition = new Vector3(visual.transform.localPosition.x, ShadowY, visual.transform.localPosition.z);
        }

        internal bool TryGetCollapsePosition(out Vector2 position)
        {
            position = actor.Body.position;
            if (bodyPrefab == null || !TryFindBodyPosition(bodyPrefab, DesiredBodyPosition, out Vector2 placement))
                return false;
            position.x = placement.x;
            return true;
        }

        private bool TryFindBodyPosition(GameObject prefab, Vector2 desired, out Vector2 position)
        {
            position = desired;
            if (!prefab.TryGetComponent(out BoxCollider2D shape)) return false;

            Vector2 scale = prefab.transform.localScale;
            scale = new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            Vector2 size = Vector2.Scale(shape.size, scale);
            Vector2 offset = Vector2.Scale(shape.offset, scale);
            float left = offset.x - size.x * 0.5f;
            float right = offset.x + size.x * 0.5f;
            var visual = prefab.GetComponentInChildren<SpriteRenderer>();
            if (visual != null && visual.sprite != null)
            {
                // The sprite can extend past the platform collider, especially at its head and feet.
                Bounds art = visual.sprite.bounds;
                float center = visual.transform.TransformPoint(art.center).x - prefab.transform.position.x;
                float halfWidth = Mathf.Abs(art.extents.x * visual.transform.lossyScale.x);
                left = Mathf.Min(left, center - halfWidth);
                right = Mathf.Max(right, center + halfWidth);
            }
            offset.x = (left + right) * 0.5f * actor.Facing;
            size.x = right - left;
            // Allow the small contact overlap with the platform below a grounded Runner.
            size.y = Mathf.Max(0.01f, size.y - 0.04f);

            if (IsPlacementClear(desired + offset, size)) return true;
            for (int step = 1; step <= PlacementSteps; step++)
            {
                Vector2 shift = Vector2.right * (PlacementStep * step * actor.Facing);
                position = desired - shift;
                if (IsPlacementClear(position + offset, size)) return true;
                position = desired + shift;
                if (IsPlacementClear(position + offset, size)) return true;
            }
            return false;
        }

        private bool IsPlacementClear(Vector2 center, Vector2 size)
        {
            int count = Physics2D.OverlapBox(center, size, 0f, placementFilter, placementHits);
            if (count == placementHits.Length) return false;
            for (int index = 0; index < count; index++)
            {
                Collider2D hit = placementHits[index];
                if (hit.attachedRigidbody == actor.Body) continue;
                if (hit.usedByEffector && hit.TryGetComponent(out PlatformEffector2D platform) && platform.useOneWay) continue;
                return false;
            }
            return true;
        }

        public bool RecallLast()
        {
            if (bodies.Count == 0) return false;
            int last = bodies.Count - 1;
            var (bottle, spent, plank) = bodies[last];
            if (plank != null)
            {
                plank.SetActive(false);
                Destroy(plank);
            }
            bodies.RemoveAt(last);
            Vector2 from = actor.Body.position;
            Warp(bottle.WakePosition, from);
            foreach (var b in spent) if (b != null) b.Restore(actor.Shape);
            PassThroughOverlaps();
            actor.RequestFx(AbilityFxCues.BodyRecall, actor.Body.position, Vector2.zero);
            return true;
        }
        public void ResetBodies()
        {
            foreach (var entry in bodies)
            {
                if (entry.plank != null) { entry.plank.SetActive(false); Destroy(entry.plank); }
                foreach (var b in entry.spent) if (b != null) b.ReleaseBody();
            }
            bodies.Clear();
            sampledFeet = false;
            anchors.Clear();
            RestorePassing(force: true);
        }

        private void PassThroughOverlaps()
        {
            if (throwBodyPrefab == null) return; // Day3/Day4 keep their own body rules
            Physics2D.SyncTransforms();
            Bounds me = actor.Shape.bounds;
            foreach (var (_, _, plank) in bodies)
            {
                if (plank == null) continue;
                foreach (var c in plank.GetComponentsInChildren<Collider2D>())
                    if (!c.isTrigger && c.bounds.Intersects(me) && !passing.Contains(c)) { Physics2D.IgnoreCollision(actor.Shape, c, true); passing.Add(c); }
            }
        }
        private void RestorePassing(bool force = false)
        {
            for (int i = passing.Count - 1; i >= 0; i--)
            {
                var c = passing[i];
                if (c != null && !force && c.bounds.Intersects(actor.Shape.bounds)) continue;
                if (c != null && actor.Shape != null) Physics2D.IgnoreCollision(actor.Shape, c, false);
                passing.RemoveAt(i);
            }
        }
        private void FixedUpdate()
        {
            if (passing.Count > 0) RestorePassing();
            Bounds feet = actor.Shape.bounds;
            bool ascending = actor.Body.linearVelocity.y > 0f;
            if (sampledFeet && bodies.Count > 0 && actor.Body.simulated && !actor.Motor.HasMotionControl
                && !actor.Motor.IsGrounded && !ascending)
                CatchBodyLanding(feet, wasAscending);
            wasAscending = ascending;
            previousFeet = actor.Shape.bounds.min.y;
            sampledFeet = true;
        }

        private void CatchBodyLanding(Bounds feet, bool atJumpApex)
        {
            // Let a full jump play out. At the apex, catch an ordinary body the runner actually reached from below.
            const float lip = 0.08f;
            float bestTop = float.PositiveInfinity;
            Collider2D support = null;
            foreach (var entry in bodies)
            {
                if (entry.plank == null || !entry.plank.TryGetComponent(out BoxCollider2D platform) || platform.isTrigger) continue;
                Bounds b = platform.bounds;
                if (feet.max.x < b.min.x + 0.04f || feet.min.x > b.max.x - 0.04f) continue;
                float top = b.max.y;
                if (feet.min.y > top + 0.012f || top >= bestTop) continue;
                bool crossedTop = previousFeet >= top - lip &&
                    top - feet.min.y <= lip + Mathf.Abs(actor.Body.linearVelocity.y) * Time.fixedDeltaTime;
                bool jumpedIntoBody = atJumpApex && feet.max.y >= b.min.y && previousFeet < top;
                if (!crossedTop && !jumpedIntoBody) continue;
                support = platform;
                bestTop = top;
            }
            if (support == null) return;
            // Start a fresh contact from above. BoxCollider2D.bounds omits the rounded skin
            // of the runner's feet; leaving that skin inside the plank keeps the underside contact alive.
            float skin = actor.Shape is BoxCollider2D box ? box.edgeRadius * Mathf.Abs(box.transform.lossyScale.y) : 0f;
            float clearance = skin + 3f * Physics2D.defaultContactOffset;
            float lift = Mathf.Max(0f, bestTop + clearance - feet.min.y);
            int count = actor.Shape.Cast(Vector2.up, placementFilter, headroom, lift);
            if (count == headroom.Length) return;
            for (int i = 0; i < count; i++)
                if (headroom[i].collider != support && headroom[i].normal.y < -0.5f && (headroom[i].distance > 0f || headroom[i].collider.bounds.center.y > feet.center.y)) return;
            if (passing.Remove(support)) Physics2D.IgnoreCollision(actor.Shape, support, false);
            actor.Body.position += Vector2.up * lift;
            actor.Body.linearVelocity = new Vector2(actor.Body.linearVelocity.x, 0f);
        }
        private void Warp(Vector2 destination, Vector2 origin)
        {
            sampledFeet = false;
            actor.RequestFx(AbilityFxCues.Teleport, origin, Vector2.up);
            actor.Motor.Relocate(destination);
            actor.RequestFx(AbilityFxCues.Teleport, destination, Vector2.up);
        }
    }
}
