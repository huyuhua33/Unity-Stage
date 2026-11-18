using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Day3Patrol : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private float speed = 1.72f;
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
            Vector2 ahead = position + new Vector2(direction * 0.48f, 0.38f);
            if (Physics2D.Raycast(ahead, Vector2.right * direction, filter, hits, 0.08f) > 0) direction = -direction;
            float groundDistance = float.PositiveInfinity;
            int count = Physics2D.Raycast(position + Vector2.up * 0.05f, Vector2.down, filter, hits, 0.3f);
            for (int i = 0; i < count; i++)
                if (hits[i].collider.transform != transform && hits[i].distance > 0f) groundDistance = Mathf.Min(groundDistance, hits[i].distance);
            if (groundDistance < 0.12f)
            {
                fallingSpeed = 0f;
                Vector2 ledge = position + Vector2.right * direction * 0.5f + Vector2.up * 0.08f;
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
        public void ResetPatrol()
        {
            body.position = home;
            fallingSpeed = 0f;
            direction = -1;
            gameObject.SetActive(true);
        }
    }
}
