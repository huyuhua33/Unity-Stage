using System.Collections;
using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public sealed class StageFallingLight : MonoBehaviour
    {
        [SerializeField] private PlatformerMotor player;
        [SerializeField] private Sprite[] shatterFrames;
        [SerializeField, Min(0.1f)] private float alertRange = 0.95f;
        [SerializeField, Min(0.1f)] private float warningSeconds = 0.55f;
        [SerializeField, Min(0.1f)] private float dropDistance = 2.15f;
        [SerializeField, Min(0.1f)] private float dropAcceleration = 25f;

        private Rigidbody2D body;
        private SpriteRenderer visual;
        private BoxCollider2D hitbox;
        private Sprite intact;
        private Vector2 home;
        private float speed;
        private Coroutine sequence;
        private bool falling;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            visual = GetComponent<SpriteRenderer>();
            hitbox = GetComponent<BoxCollider2D>();
            intact = visual.sprite;
            home = body.position;
        }

        private void FixedUpdate()
        {
            if (falling)
            {
                speed += dropAcceleration * Time.fixedDeltaTime;
                float floor = home.y - dropDistance;
                float nextY = Mathf.Max(floor, body.position.y - speed * Time.fixedDeltaTime);
                body.MovePosition(new Vector2(home.x, nextY));
                if (body.position.y <= floor + 0.001f)
                {
                    falling = false;
                    hitbox.enabled = false;
                    sequence = StartCoroutine(Shatter());
                }
                return;
            }

            Vector2 offset = player.Position - home;
            if (sequence == null && Mathf.Abs(offset.x) < alertRange && offset.y < 0f &&
                offset.y > -dropDistance - 0.9f)
                sequence = StartCoroutine(Warn());
        }

        private IEnumerator Warn()
        {
            for (float elapsed = 0f; elapsed < warningSeconds; elapsed += Time.deltaTime)
            {
                visual.color = Mathf.Repeat(elapsed * 8f, 1f) < 0.5f
                    ? Color.white
                    : new Color(1f, 0.55f, 0.3f, 0.55f);
                yield return null;
            }

            visual.color = Color.white;
            hitbox.enabled = true;
            falling = true;
        }

        private IEnumerator Shatter()
        {
            foreach (Sprite frame in shatterFrames)
            {
                visual.sprite = frame;
                yield return new WaitForSeconds(0.055f);
            }
            visual.enabled = false;
        }

        public void ResetObstacle()
        {
            if (sequence != null)
                StopCoroutine(sequence);

            sequence = null;
            falling = false;
            speed = 0f;
            body.position = home;
            body.linearVelocity = Vector2.zero;
            hitbox.enabled = false;
            visual.sprite = intact;
            visual.color = Color.white;
            visual.enabled = true;
        }
    }
}
