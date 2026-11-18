using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    public sealed class Day2Narrative : LevelNarrative
    {
        [SerializeField] private Day3Bottle firstBottle;
        [SerializeField] private WorldStageObject firstChangedGround;
        [SerializeField] private float groundApproachDistance = 6f;
        private bool initialGroundVisible;
        private bool wasTaken, wasNearChangedGround;

        protected override void Start()
        {
            initialGroundVisible = firstChangedGround != null && firstChangedGround.Content.activeSelf;
            base.Start();
        }
        protected override void PollSignals()
        {
            bool taken = firstBottle != null && firstBottle.IsTaken;
            if (taken && !wasTaken) Request("day2.first-bottle");
            wasTaken = taken;
            if (firstChangedGround == null || firstChangedGround.Content == null) return;
            bool changed = firstChangedGround.Content.activeSelf != initialGroundVisible;
            bool nearby = Mathf.Abs(Actor.Position.x - firstChangedGround.transform.position.x) <= groundApproachDistance;
            if (changed && nearby && !wasNearChangedGround) Request("day2.world-change");
            wasNearChangedGround = changed && nearby;
        }
    }
}
