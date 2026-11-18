using System.Collections.Generic;
using UnityEngine;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterAbilityController))]
    public sealed class Day3BodyController : MonoBehaviour
    {
        [SerializeField] private GameObject bodyPrefab;
        private readonly List<(Day3AnchorBottle bottle, GameObject plank)> bodies = new();
        private CharacterAbilityController actor;
        private Day3AnchorBottle anchor;
        public bool HasAnchor => anchor != null && !anchor.HoldsBody;
        public int BodyCount => bodies.Count;

        private void Awake() => actor = GetComponent<CharacterAbilityController>();
        private void OnEnable() => actor.RuntimeReset += ResetBodies;
        private void OnDisable()
        {
            actor.RuntimeReset -= ResetBodies;
            ResetBodies();
        }
        public void SetAnchor(Day3AnchorBottle bottle) => anchor = bottle;
        public bool UseBody()
        {
            if (actor.Grade == 0) return RecallLast();
            if (!HasAnchor || bodyPrefab == null) return false;
            Day3AnchorBottle bottle = anchor;
            Vector2 from = actor.Body.position;
            float feet = actor.Shape.bounds.min.y;
            GameObject plank = Instantiate(bodyPrefab, new Vector3(from.x, feet + 0.17f, 0f), Quaternion.identity);
            // A body remains level in the air, even when it was placed from a moving cart.
            Vector3 scale = plank.transform.localScale;
            scale.x = Mathf.Abs(scale.x) * actor.Facing;
            plank.transform.localScale = scale;
            bodies.Add((bottle, plank));
            bottle.HoldBody(this);
            anchor = null;
            actor.TrySetGrade(0);
            Warp(bottle.WakePosition, from);
            actor.RequestFx(AbilityFxCues.BodyLeave, actor.Body.position, Vector2.zero);
            return true;
        }
        public bool RecallLast()
        {
            if (bodies.Count == 0) return false;
            Day3AnchorBottle bottle = bodies[bodies.Count - 1].bottle;
            Vector2 from = actor.Body.position;
            Recall(bottle);
            Warp(bottle.WakePosition, from);
            actor.RequestFx(AbilityFxCues.BodyRecall, actor.Body.position, Vector2.zero);
            return true;
        }
        public void Recall(Day3AnchorBottle bottle)
        {
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                if (bodies[i].bottle != bottle) continue;
                if (bodies[i].plank != null)
                {
                    bodies[i].plank.SetActive(false);
                    Destroy(bodies[i].plank);
                }
                bodies.RemoveAt(i);
            }
            bottle.ReleaseBody();
        }
        public void ResetBodies()
        {
            foreach (var entry in bodies)
            {
                if (entry.plank != null) { entry.plank.SetActive(false); Destroy(entry.plank); }
                if (entry.bottle != null) entry.bottle.ReleaseBody();
            }
            bodies.Clear();
            anchor = null;
        }
        private void Warp(Vector2 destination, Vector2 origin)
        {
            actor.RequestFx(AbilityFxCues.Teleport, origin, Vector2.up);
            actor.Motor.Relocate(destination);
            actor.RequestFx(AbilityFxCues.Teleport, destination, Vector2.up);
        }
    }
}
