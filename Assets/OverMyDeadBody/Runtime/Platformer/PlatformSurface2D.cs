using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-50)]
    public sealed class PlatformSurface2D : MonoBehaviour
    {
        [SerializeField] private float beltSpeed;
        [SerializeField, Tooltip("Travel from the placed position, in world units.")]
        private Vector2 travel;
        [SerializeField, Min(0.1f)] private float secondsPerLeg = 1.4f;
        [SerializeField, Min(0f)] private float dwellSeconds = 0.5f;

        private Rigidbody2D body;
        private Vector2 origin;
        private float elapsed;

        public Vector2 Velocity { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            origin = transform.position;
            Velocity = new Vector2(beltSpeed, 0f);
        }

        private void FixedUpdate()
        {
            if (body == null || travel == Vector2.zero)
                return;

            float step = Time.fixedDeltaTime;
            elapsed += step;
            float leg = secondsPerLeg + dwellSeconds;
            float cycle = Mathf.Repeat(elapsed, leg * 2f);
            float fraction = cycle < leg
                ? Mathf.Clamp01((cycle - dwellSeconds) / secondsPerLeg)
                : 1f - Mathf.Clamp01((cycle - leg - dwellSeconds) / secondsPerLeg);
            Vector2 next = origin + travel * Mathf.SmoothStep(0f, 1f, fraction);
            Velocity = (next - body.position) / step + new Vector2(beltSpeed, 0f);
            body.MovePosition(next);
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
