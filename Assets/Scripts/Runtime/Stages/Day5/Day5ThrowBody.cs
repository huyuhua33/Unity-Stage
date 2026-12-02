using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    // Day 4 tier-2 body: fixed where it was left (even mid-air); running or dropping into it throws Jimmy (Day5Launcher).
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider2D))]
    public sealed class Day5ThrowBody : MonoBehaviour
    {
        public static readonly List<Day5ThrowBody> Active = new();
        private BoxCollider2D box;
        internal float cool;
        internal bool touching = true, fresh;
        public Bounds Bounds => box.bounds;
        private void Awake() => box = GetComponent<BoxCollider2D>();
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);
        // Warped back onto the body: the next step in any direction fires it.
        private void Start()
        {
            var runner = FindAnyObjectByType<Day5Launcher>();
            fresh = runner != null && runner.Shape.bounds.Intersects(Bounds);
        }
    }
}
