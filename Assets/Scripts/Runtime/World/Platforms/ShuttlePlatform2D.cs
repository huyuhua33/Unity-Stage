using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace OverMyDeadBody
{
    // Moves back and forth at a constant speed between two x limits (carts and patrols).
    // As a surface it carries riders; the importer computes the limits from the room's tiles.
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
        [SerializeField, Tooltip("Mirrored to face the direction of travel.")]
        private Transform visual;

        private Rigidbody2D body;
        private float home, minX, maxX;
        private int direction;
        private float visualScaleX;

        public Vector2 Velocity { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            home = body.position.x;
            minX = home - leftTravel;
            maxX = home + rightTravel;
            direction = startRight ? 1 : -1;
            if (visual != null) visualScaleX = Mathf.Abs(visual.localScale.x);
            Face();
        }

        private void FixedUpdate()
        {
            float step = Time.fixedDeltaTime;
            float x = body.position.x + direction * speed * step;
            // Web cart: when the step ahead would cross the limit in its direction it turns and does not move this step.
            // Only the limit ahead counts, so a cart placed overlapping a wall still leaves it.
            // (the web cart's steps land exactly on the limit: arrive there first, then spend one step turning)
            float limit = direction > 0 ? maxX : minX;
            if (direction > 0 ? x > maxX + 1e-4f : x < minX - 1e-4f)
            {
                x = Mathf.Abs(body.position.x - limit) > 1e-4f ? limit : body.position.x;
            }
            if (Mathf.Abs(body.position.x - limit) <= 1e-4f && Mathf.Abs(x - body.position.x) <= 1e-4f)
            {
                direction = -direction;
                Face();
                if (Autopilot.Trace) Debug.Log($"[AUTO] cartflip {name} {Time.fixedTimeAsDouble:F4} x{x:F4} dir{direction}");
            }

            Velocity = new Vector2((x - body.position.x) / step, 0f);
            body.MovePosition(new Vector2(x, body.position.y));
        }

        public void ResetShuttle()
        {
            body.position = new Vector2(home, body.position.y);
            direction = startRight ? 1 : -1;
            Velocity = Vector2.zero;
            Face();
        }

        private void Face()
        {
            if (visual == null) return;
            Vector3 scale = visual.localScale;
            scale.x = visualScaleX * direction;
            visual.localScale = scale;
        }
    }
}
