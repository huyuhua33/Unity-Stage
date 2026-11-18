using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D), typeof(SpriteRenderer))]
    public sealed class Day3Faller : MonoBehaviour
    {
        private Vector3 home;
        private SpriteRenderer visual;
        private PlatformerMotor player;
        private float warning, speed;
        private bool triggered;
        private void Awake()
        {
            home = transform.position;
            visual = GetComponent<SpriteRenderer>();
            player = FindAnyObjectByType<PlatformerMotor>();
        }
        private void FixedUpdate()
        {
            if (player == null) return;
            if (!triggered && Mathf.Abs(player.Position.x - home.x) < 1.2f && player.Position.y < home.y)
                triggered = true;
            if (!triggered) return;
            warning += Time.fixedDeltaTime;
            if (warning < 0.8f) { visual.enabled = Mathf.Repeat(warning * 8f, 1f) < 0.5f; return; }
            visual.enabled = true;
            speed += 46.875f * Time.fixedDeltaTime;
            transform.position += Vector3.down * speed * Time.fixedDeltaTime;
            if (transform.position.y < home.y - 10f) gameObject.SetActive(false);
        }
        public void ResetFaller()
        {
            triggered = false;
            warning = speed = 0f;
            transform.position = home;
            visual.enabled = true;
            gameObject.SetActive(true);
        }
    }
}
