using System;
using UnityEngine;

namespace OverMyDeadBody
{
    // Keep the authored horizontal animation; only the placement anchor follows the road.
    [DisallowMultipleComponent, DefaultExecutionOrder(200)]
    public sealed class Day2RoadFollower : MonoBehaviour
    {
        [SerializeField] private Transform feet;
        [SerializeField] private Collider2D[] roadSurfaces = Array.Empty<Collider2D>();

        private void LateUpdate() => FollowRoad();

        public void FollowRoad()
        {
            if (feet == null) return;
            float top = float.NegativeInfinity;
            foreach (var surface in roadSurfaces)
            {
                if (surface == null || !surface.enabled || surface.isTrigger || !surface.gameObject.activeInHierarchy) continue;
                Bounds bounds = surface.bounds;
                if (feet.position.x < bounds.min.x || feet.position.x > bounds.max.x) continue;
                top = Mathf.Max(top, bounds.max.y);
            }
            if (float.IsNegativeInfinity(top)) return;
            Vector3 position = transform.position;
            position.y += top - feet.position.y;
            transform.position = position;
        }
    }
}
