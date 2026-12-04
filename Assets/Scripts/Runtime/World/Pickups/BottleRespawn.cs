using UnityEngine;

namespace OverMyDeadBody
{
    internal struct BottleRespawn
    {
        public const float Delay = 2.5f;
        private float? readyAt;
        private Collider2D runner;
        private float duration;

        public bool Pending => readyAt.HasValue;
        public float Fill => !Pending ? 0f : duration <= 0f ? 1f :
            Mathf.Clamp01(1f - (readyAt.Value - Time.time) / duration);

        public void Schedule(Collider2D runner, float delay)
        {
            this.runner = runner;
            duration = delay;
            readyAt = Time.time + delay;
        }

        public bool IsReady(Collider2D trigger) => Pending && Time.time >= readyAt.Value
            && (runner == null || !trigger.bounds.Intersects(runner.bounds));
    }
}
