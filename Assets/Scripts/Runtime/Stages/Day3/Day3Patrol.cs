using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Day3Patrol : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private float speed = 1.72f;
        [SerializeField, Min(0f)] private float wallProbeHalfWidth = HalfWidth;
        private Rigidbody2D body;
        private Vector2 home;
        private float fallingSpeed;
        private int direction = -1;
        private float facingScale;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[16];
        private ContactFilter2D filter;
        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            home = body.position;
            facingScale = visual != null ? Mathf.Abs(visual.localScale.x) : 1f;
            filter.useTriggers = false;
        }
        private void FixedUpdate()
        {
            Vector2 position = body.position;
            float step = Time.fixedDeltaTime;
            // Web rule: turn when the leading edge after this step would enter a wall, leave the floor, or meet a body.
            float edge = position.x + direction * (HalfWidth + speed * step);
            Vector2 ahead = new Vector2(position.x + direction * (wallProbeHalfWidth - 0.01f), position.y + 0.16f);
            if (Wall(Physics2D.Raycast(ahead, Vector2.right * direction, filter, hits, speed * step + 0.01f)) || BodyAhead(position, edge)) direction = -direction;
            float groundDistance = float.PositiveInfinity;
            int count = Physics2D.Raycast(position + Vector2.up * 0.05f, Vector2.down, filter, hits, 0.3f);
            for (int i = 0; i < count; i++)
                if (hits[i].collider.transform != transform && hits[i].distance > 0f) groundDistance = Mathf.Min(groundDistance, hits[i].distance);
            if (groundDistance < 0.12f)
            {
                fallingSpeed = 0f;
                Vector2 ledge = new Vector2(edge, position.y + 0.08f);
                if (Physics2D.Raycast(ledge, Vector2.down, filter, hits, 0.25f) == 0) direction = -direction;
            }
            else fallingSpeed = Mathf.Max(-22f, fallingSpeed - 31.25f * step);
            body.MovePosition(position + new Vector2(direction * speed, fallingSpeed) * step);
            if (visual != null)
            {
                Vector3 scale = visual.localScale;
                scale.x = facingScale * direction;
                visual.localScale = scale;
            }
            if (position.y < home.y - 12f) gameObject.SetActive(false);
        }
        // Web: a shutter is only a wall for the character.
        private bool Wall(int count)
        {
            for (int i = 0; i < count; i++) if (!(hits[i].collider.GetComponentInParent<Day3Shutter>() is Day3Shutter z && z.Slab == hits[i].collider)) return true;
            return false;
        }
        // Web bodyAhead: a body (84 px wide) blocks from its top down to 62 px below it.
        private bool BodyAhead(Vector2 position, float edge)
        {
            float left = Mathf.Min(edge, position.x) - (direction > 0 ? HalfWidth : 0f), right = Mathf.Max(edge, position.x) + (direction < 0 ? HalfWidth : 0f);
            foreach (var plank in Day3BodyPlank.Active)
            {
                Bounds b = plank.GetComponent<Collider2D>() is Collider2D c ? c.bounds : new Bounds(plank.transform.position, Vector3.one);
                if (direction * (b.center.x - position.x) <= 0f) continue;
                float top = b.max.y, bottom = top - 62f / 64f;
                if (b.min.x < right && b.max.x > left && bottom < position.y + Height && top > position.y) return true;
            }
            return false;
        }
        private const float HalfWidth = 22f / 64f, Height = 110f / 64f;

        public void ResetPatrol()
        {
            body.position = home;
            fallingSpeed = 0f;
            direction = -1;
            gameObject.SetActive(true);
        }
    }
}
