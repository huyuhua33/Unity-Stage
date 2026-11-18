using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    public sealed class Day2Narrative : LevelNarrative
    {
        [SerializeField] private Day3Bottle firstBottle;
        [SerializeField] private WorldStageObject firstChangedGround;
        [SerializeField] private float groundApproachDistance = 6f;
        [SerializeField, Min(0f)] private float observationSeconds = 0.8f;
        private bool groundWasVisible, wasTaken;
        private float observedAt = float.PositiveInfinity;
        private Camera sceneCamera;

        protected override void Start()
        {
            sceneCamera = Camera.main;
            groundWasVisible = firstChangedGround != null && firstChangedGround.Content != null && firstChangedGround.Content.activeSelf;
            base.Start();
        }
        protected override void PollSignals()
        {
            bool taken = firstBottle != null && firstBottle.IsTaken;
            if (taken && !wasTaken) Request("day2.first-bottle");
            wasTaken = taken;
            if (firstChangedGround == null || firstChangedGround.Content == null) return;
            bool visible = firstChangedGround.Content.activeSelf;
            bool nearby = Mathf.Abs(Actor.Position.x - firstChangedGround.transform.position.x) <= groundApproachDistance;
            bool inView = IsGroundInView();
            if (visible != groundWasVisible)
                observedAt = nearby && inView ? Time.time : float.PositiveInfinity;
            groundWasVisible = visible;
            if (!nearby || !inView) observedAt = float.PositiveInfinity;
            if (Time.time - observedAt >= observationSeconds)
            {
                Request("day2.world-change");
                observedAt = float.PositiveInfinity;
            }
        }

        private bool IsGroundInView()
        {
            if (sceneCamera == null) return false;
            var room = sceneCamera.GetComponent<RoomCameraController>();
            if (room != null && room.IsTransitioning) return false;
            foreach (var renderer in firstChangedGround.Content.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Bounds bounds = renderer.bounds;
                Vector3 min = sceneCamera.WorldToViewportPoint(bounds.min);
                Vector3 max = sceneCamera.WorldToViewportPoint(bounds.max);
                if (max.x > 0.05f && min.x < 0.95f && max.y > 0.05f && min.y < 0.95f && min.z > 0f) return true;
            }
            return false;
        }

        protected override void OnRespawn()
        {
            base.OnRespawn();
            observedAt = float.PositiveInfinity;
            wasTaken = firstBottle != null && firstBottle.IsTaken;
            groundWasVisible = firstChangedGround != null && firstChangedGround.Content != null && firstChangedGround.Content.activeSelf;
        }
    }
}
