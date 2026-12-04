using UnityEngine;

namespace OverMyDeadBody
{
    internal struct BottleRespawn
    {
        public const float Delay = 3f;
        private float? readyAt;
        private Collider2D runner;

        public bool Pending => readyAt.HasValue;

        public void Schedule(Collider2D runner, float delay)
        {
            this.runner = runner;
            readyAt = Time.time + delay;
        }

        public bool IsReady(Collider2D trigger) => Pending && Time.time >= readyAt.Value
            && (runner == null || !trigger.bounds.Intersects(runner.bounds));
    }
}
