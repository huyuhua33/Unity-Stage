using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class Day3Flame : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField, Min(0.1f)] private float period = 2.4f;
        [SerializeField] private float phase;
        private BoxCollider2D trigger;
        private void Awake() => trigger = GetComponent<BoxCollider2D>();
        private void Start() => HazardOutline.Attach(this, trigger, visual: visual, pulse: true);
        private void FixedUpdate()
        {
            bool burning = Mathf.Repeat(Time.time + phase, period) < period * 0.55f;
            trigger.enabled = burning;
            visual.color = burning ? new Color(1f, 0.45f, 0.15f, 0.9f) : new Color(0.45f, 0.16f, 0.12f, 0.4f);
        }
        private void OnTriggerStay2D(Collider2D other)
        {
            if (other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent<LevelProgressController>(out var progress) && progress.TouchesHazard(trigger))
                progress.ReceiveHazard(CharacterHazardKind.Generic);
        }
    }
}
