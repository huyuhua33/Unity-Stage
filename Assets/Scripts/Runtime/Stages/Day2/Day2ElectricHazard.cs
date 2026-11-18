using System;
using UnityEngine;

namespace OverMyDeadBody
{
    // The existing LevelTrigger owns damage/respawn; this component only powers
    // its trigger and presents the imported warning/off/electrified poses.
    public sealed class Day2ElectricHazard : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Collider2D hitbox;
        [SerializeField] private Sprite unpoweredSprite;
        [SerializeField] private Sprite[] frames = Array.Empty<Sprite>();
        [SerializeField, Min(0.1f)] private float offSeconds = 2.2f;
        [SerializeField, Min(0.1f)] private float onSeconds = 1.4f;
        [SerializeField, Min(0f)] private float warningSeconds = 0.45f;
        [SerializeField, Min(1f)] private float framesPerSecond = 14f;
        [SerializeField, Min(0f)] private float phaseOffset;
        [SerializeField, Tooltip("Start powered when this world-state obstacle reappears.")]
        private bool powerOnWorldRestore;

        private float origin;
        private bool hasBeenEnabled;
        public bool IsPowered { get; private set; }

        private void OnEnable()
        {
            ResetObstacle();
            if (powerOnWorldRestore && hasBeenEnabled)
            {
                origin = Time.time + phaseOffset - offSeconds - 0.01f;
                Apply();
            }
            hasBeenEnabled = true;
        }
        private void OnDisable()
        {
            if (hitbox != null) hitbox.enabled = false;
            IsPowered = false;
        }

        public void ResetObstacle()
        {
            origin = Time.time;
            Apply();
        }

        private void Update() => Apply();

        private void Apply()
        {
            if (visual == null || hitbox == null) return;
            float elapsed = Time.time - origin + phaseOffset;
            float phase = Mathf.Repeat(elapsed, offSeconds + onSeconds);
            IsPowered = phase >= offSeconds;
            if (hitbox.enabled != IsPowered) hitbox.enabled = IsPowered;
            if (IsPowered && frames.Length > 0)
            {
                visual.sprite = frames[Mathf.FloorToInt(elapsed * framesPerSecond) % frames.Length];
                visual.color = Color.white;
            }
            else
            {
                visual.sprite = unpoweredSprite;
                bool warning = phase >= offSeconds - Mathf.Min(warningSeconds, offSeconds);
                visual.color = warning && Mathf.Repeat(elapsed * 8f, 1f) < 0.5f
                    ? new Color(1f, 0.65f, 0.22f) : Color.white;
            }
        }
    }
}
