using DG.Tweening;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-50)]
    public sealed class PlatformSurface2D : MonoBehaviour, IPlatformSurface
    {
        [SerializeField] private float beltSpeed;
        [SerializeField, Tooltip("Travel from the placed position, in world units.")]
        private Vector2 travel;
        [SerializeField, Min(0.1f)] private float secondsPerLeg = 1.4f;
        [SerializeField, Min(0f)] private float dwellSeconds = 0.5f;

        private Rigidbody2D body;
        private Vector2 origin;
        private float elapsed;
        private float fraction;
        private Sequence route;

        public Vector2 Velocity { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            origin = transform.position;
            Velocity = new Vector2(beltSpeed, 0f);
            if (body == null || travel == Vector2.zero)
                return;

            // The route is authored with DOTween but sampled here, so the platform still moves
            // (and publishes Velocity) before riders read it in their own FixedUpdate.
            route = DOTween.Sequence()
                .AppendInterval(dwellSeconds)
                .Append(DOTween.To(() => 0f, f => fraction = f, 1f, secondsPerLeg).SetEase(SmoothStep))
                .AppendInterval(dwellSeconds)
                .Append(DOTween.To(() => 1f, f => fraction = f, 0f, secondsPerLeg).SetEase(SmoothStep))
                .SetAutoKill(false)
                .SetLink(gameObject)
                .Pause();
        }

        private void FixedUpdate()
        {
            if (route == null)
                return;

            float step = Time.fixedDeltaTime;
            elapsed += step;
            route.Goto(Mathf.Repeat(elapsed, route.Duration()));
            Vector2 next = origin + travel * fraction;
            Velocity = (next - body.position) / step + new Vector2(beltSpeed, 0f);
            body.MovePosition(next);
        }

        private static float SmoothStep(float time, float duration, float overshoot, float period)
        {
            float t = time / duration;
            return t * t * (3f - 2f * t);
        }

        private void OnDrawGizmosSelected()
        {
            if (travel == Vector2.zero)
                return;

            Vector3 start = Application.isPlaying ? (Vector3)origin : transform.position;
            Gizmos.color = new Color(1f, 0.7f, 0.28f);
            Gizmos.DrawLine(start, start + (Vector3)travel);
            Gizmos.DrawWireSphere(start + (Vector3)travel, 0.12f);
        }
    }
}
