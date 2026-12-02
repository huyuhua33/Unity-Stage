using System.Collections.Generic;
using UnityEngine;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterAbilityController))]
    public sealed class Day3BodyController : MonoBehaviour
    {
        [SerializeField] private GameObject bodyPrefab;
        [SerializeField, Tooltip("Day5: at 2 bottles J leaves this tier-2 body instead (costs both, wakes sober). Empty on Day3/Day4.")]
        private GameObject throwBodyPrefab;
        private readonly List<(Day3AnchorBottle bottle, GameObject plank)> bodies = new();
        private readonly List<Day3AnchorBottle> anchors = new();
        private CharacterAbilityController actor;
        // Day5 (web Day 4): bodies are platforms you land on from above only, so warping back into one leaves you standing
        // where you are; the body only carries you once you have stepped off it and come back down.
        private readonly List<Collider2D> passing = new();
        private Day3AnchorBottle LatestAnchor => anchors.Count == 0 ? null : anchors[^1];
        public bool HasAnchor => LatestAnchor != null && !LatestAnchor.HoldsBody;
        public int BodyCount => bodies.Count;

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
            if (anchors.Count > bottles)
                anchors.RemoveRange(bottles, anchors.Count - bottles);
        }

        public bool UseBody()
        {
            if (actor.Grade == 0) return RecallLast();
            if (!HasAnchor || bodyPrefab == null) return false;
            Day3AnchorBottle bottle = LatestAnchor;
            bool thrower = throwBodyPrefab != null && actor.Grade >= 2;
            if (!actor.TrySetGrade(thrower ? 0 : actor.Grade - 1)) return false;
            anchors.Remove(bottle);
            Vector2 from = actor.Body.position;
            float feet = actor.Shape.bounds.min.y;
            GameObject plank = Instantiate(thrower ? throwBodyPrefab : bodyPrefab, new Vector3(from.x, feet + 0.17f, 0f), Quaternion.identity);
            // A body remains level in the air, even when it was placed from a moving cart.
            Vector3 scale = plank.transform.localScale;
            scale.x = Mathf.Abs(scale.x) * actor.Facing;
            plank.transform.localScale = scale;
            bodies.Add((bottle, plank));
            bottle.HoldBody();
            Warp(bottle.WakePosition, from);
            PassThroughOverlaps();
            actor.RequestFx(AbilityFxCues.BodyLeave, from, Vector2.zero);
            return true;
        }
        public bool RecallLast()
        {
            if (bodies.Count == 0) return false;
            int last = bodies.Count - 1;
            var (bottle, plank) = bodies[last];
            if (plank != null)
            {
                plank.SetActive(false);
                Destroy(plank);
            }
            bodies.RemoveAt(last);
            bottle.ReleaseBody();
            Vector2 from = actor.Body.position;
            Warp(bottle.WakePosition, from);
            PassThroughOverlaps();
            actor.RequestFx(AbilityFxCues.BodyRecall, actor.Body.position, Vector2.zero);
            return true;
        }
        public void ResetBodies()
        {
            foreach (var entry in bodies)
            {
                if (entry.plank != null) { entry.plank.SetActive(false); Destroy(entry.plank); }
                if (entry.bottle != null) entry.bottle.ReleaseBody();
            }
            bodies.Clear();
            anchors.Clear();
            RestorePassing(force: true);
        }

        private void PassThroughOverlaps()
        {
            if (throwBodyPrefab == null) return; // Day3/Day4 keep their own body rules
            Physics2D.SyncTransforms();
            Bounds me = actor.Shape.bounds;
            foreach (var (_, plank) in bodies)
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
        private void FixedUpdate() { if (passing.Count > 0) RestorePassing(); }
        private void Warp(Vector2 destination, Vector2 origin)
        {
            actor.RequestFx(AbilityFxCues.Teleport, origin, Vector2.up);
            actor.Motor.Relocate(destination);
            actor.RequestFx(AbilityFxCues.Teleport, destination, Vector2.up);
        }
    }
}
