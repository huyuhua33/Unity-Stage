using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace OverMyDeadBody
{
    // Moves between two limits on one axis and reports its velocity to riders.
    [DisallowMultipleComponent, DefaultExecutionOrder(-50), RequireComponent(typeof(Rigidbody2D))]
    [MovedFrom(true, "OverMyDeadBody", "Assembly-CSharp", "Day3Shuttle")]
    public sealed class ShuttlePlatform2D : MonoBehaviour, IPlatformSurface
    {
        [SerializeField, Min(0f)] private float speed = 3f;
        [SerializeField, Tooltip("Distance it can travel left of where it is placed (negative: it may not come back that far).")]
        private float leftTravel;
        [SerializeField, Tooltip("Distance it can travel right of where it is placed.")]
        private float rightTravel;
        [SerializeField] private bool startRight = true;
        [SerializeField] private bool vertical;
        [SerializeField, Tooltip("Mirrored to face the direction of travel.")]
        private Transform visual;

        private Rigidbody2D body;
        private Vector2 axis;
        private float home, minimum, maximum;
        private int direction;
        private float visualScaleX;

        public Vector2 Velocity { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            axis = vertical ? Vector2.up : Vector2.right;
            home = Vector2.Dot(body.position, axis);
            minimum = home - leftTravel;
            maximum = home + rightTravel;
            direction = startRight ? 1 : -1;
            if (visual != null) visualScaleX = Mathf.Abs(visual.localScale.x);
            Face();
        }

        private void FixedUpdate()
        {
            float step = Time.fixedDeltaTime;
            float position = Vector2.Dot(body.position, axis);
            float next = position + direction * speed * step;
            // Web cart: when the step ahead would cross the limit in its direction it turns and does not move this step.
            // Only the limit ahead counts, so a cart placed overlapping a wall still leaves it.
            // (the web cart's steps land exactly on the limit: arrive there first, then spend one step turning)
            float limit = direction > 0 ? maximum : minimum;
            if (direction > 0 ? next > maximum + 1e-4f : next < minimum - 1e-4f)
            {
                next = Mathf.Abs(position - limit) > 1e-4f ? limit : position;
            }
            if (Mathf.Abs(position - limit) <= 1e-4f && Mathf.Abs(next - position) <= 1e-4f)
            {
                direction = -direction;
                Face();
                if (Autopilot.Trace) Debug.Log($"[AUTO] cartflip {name} {Time.fixedTimeAsDouble:F4} at {next:F4} dir{direction}");
            }

            Vector2 displacement = axis * (next - position);
            Velocity = displacement / step;
            body.MovePosition(body.position + displacement);
        }

        public void ResetShuttle()
        {
            body.position += axis * (home - Vector2.Dot(body.position, axis));
            direction = startRight ? 1 : -1;
            Velocity = Vector2.zero;
            Face();
        }

        private void Face()
        {
            if (visual == null || vertical) return;
            Vector3 scale = visual.localScale;
            scale.x = visualScaleX * direction;
            visual.localScale = scale;
        }
    }
}
