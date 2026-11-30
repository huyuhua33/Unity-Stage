using System;
using UnityEngine;

namespace OverMyDeadBody
{
    // An active cable is live for its entire lifetime. World-state content controls visibility.
    public sealed class Day2ElectricHazard : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Collider2D hitbox;
        [SerializeField] private Sprite[] frames = Array.Empty<Sprite>();
        [SerializeField, Min(1f)] private float framesPerSecond = 14f;
        [SerializeField, Min(0f)] private float phaseOffset;

        private float origin;
        public bool IsPowered => isActiveAndEnabled && hitbox != null && hitbox.enabled;

        private void OnEnable()
        {
            if (hitbox != null) hitbox.enabled = true;
            ResetObstacle();
        }
        private void OnDisable()
        {
            if (hitbox != null) hitbox.enabled = false;
        }

        public void ResetObstacle()
        {
            origin = Time.time;
            Apply();
        }

        private void Update() => Apply();

        private void Apply()
        {
            if (visual == null || frames.Length == 0) return;
            float elapsed = Time.time - origin + phaseOffset;
            visual.sprite = frames[Mathf.FloorToInt(elapsed * framesPerSecond) % frames.Length];
        }
    }
}
