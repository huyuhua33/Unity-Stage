using System;
using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D), typeof(SpriteRenderer))]
    public sealed class Day3Faller : MonoBehaviour
    {
        private const float WarningSeconds = 0.8f;
        private const float FallingFrameSeconds = 0.04f;

        [SerializeField] private Sprite[] fallingFrames = Array.Empty<Sprite>();
        [SerializeField] private GameObject hangingCables;
        [SerializeField] private bool stopOnTerrain;

        private Vector3 home;
        private SpriteRenderer visual;
        private Sprite intactSprite;
        private Vector2 intactSize;
        private PlatformerMotor player;
        private Day3Room room;
        private Day3Route route;
        private BoxCollider2D hitbox;
        private RaycastHit2D[] terrainHits;
        private float warning, speed;
        private bool triggered, landed;
        private void Awake()
        {
            home = transform.position;
            visual = GetComponent<SpriteRenderer>();
            intactSprite = visual.sprite;
            intactSize = visual.size;
            player = FindAnyObjectByType<PlatformerMotor>();
            room = GetComponentInParent<Day3Room>();
            if (player != null)
                player.TryGetComponent(out route);
            if (stopOnTerrain)
            {
                hitbox = GetComponent<BoxCollider2D>();
                terrainHits = new RaycastHit2D[8];
            }
        }
        private void FixedUpdate()
        {
            if (player == null) return;
            if (landed)
            {
                gameObject.SetActive(false);
                return;
            }
            if (!triggered)
            {
                if (room != null && route != null && route.CurrentRoom != room.id)
                    return;
                if (Mathf.Abs(player.Position.x - home.x) >= 1.2f || player.Position.y >= home.y)
                    return;
                triggered = true;
            }
            warning += Time.fixedDeltaTime;
            if (warning < WarningSeconds) { visual.enabled = Mathf.Repeat(warning * 8f, 1f) < 0.5f; return; }
            visual.enabled = true;
            DrawFallingLamp();
            speed += 46.875f * Time.fixedDeltaTime;
            float distance = speed * Time.fixedDeltaTime;
            if (stopOnTerrain)
            {
                Bounds bounds = hitbox.bounds;
                var solid = new ContactFilter2D { useTriggers = false };
                int count = Physics2D.BoxCast(bounds.center, bounds.size, 0f, Vector2.down, solid, terrainHits, distance);
                for (int i = 0; i < count; i++)
                {
                    RaycastHit2D hit = terrainHits[i];
                    if (!hit.transform.IsChildOf(transform.parent) || hit.normal.y < 0.5f)
                        continue;
                    distance = Mathf.Min(distance, hit.distance);
                    landed = true;
                }
            }
            transform.position += Vector3.down * distance;
            if (transform.position.y < home.y - 10f) gameObject.SetActive(false);
        }

        private void DrawFallingLamp()
        {
            if (fallingFrames.Length == 0)
                return;

            if (hangingCables != null && !hangingCables.activeSelf)
                hangingCables.SetActive(true);
            int frame = Mathf.Min((int)((warning - WarningSeconds) / FallingFrameSeconds), fallingFrames.Length - 1);
            Sprite sprite = fallingFrames[frame];
            if (visual.sprite == sprite)
                return;

            // The cropped animation follows the moving hitbox while the cables stay in place.
            visual.sprite = sprite;
            visual.size = sprite.rect.size * (intactSize.x / intactSprite.rect.width);
        }

        public void ResetFaller()
        {
            triggered = landed = false;
            warning = speed = 0f;
            transform.position = home;
            visual.sprite = intactSprite;
            visual.size = intactSize;
            visual.enabled = true;
            if (hangingCables != null)
                hangingCables.SetActive(false);
            gameObject.SetActive(true);
        }
    }
}
