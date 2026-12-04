using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class Day3Beam : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer ray;
        [SerializeField, Min(0.1f)] private float maximumLength = 11f;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[32];
        private readonly Collider2D[] actors = new Collider2D[8];
        private ContactFilter2D filter;
        public float Length { get; private set; }
        private void Awake() => filter.useTriggers = false;
        private void Start() => HazardOutline.Attach(this, null, followHitbox: false, visual: ray, pulse: true);
        private void FixedUpdate()
        {
            Vector2 origin = transform.position;
            Length = maximumLength;
            int count = Physics2D.Raycast(origin, Vector2.down, filter, hits, maximumLength);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.GetComponentInParent<PlatformerMotor>() != null) continue;
                if (hits[i].distance > 0.015f) Length = Mathf.Min(Length, hits[i].distance);
            }
            ray.transform.localPosition = Vector3.down * (Length * 0.5f);
            ray.size = new Vector2(0.06f, Length);
            Vector2 center = origin + Vector2.down * (Length * 0.5f);
            Vector2 size = new(0.045f, Mathf.Max(0.01f, Length - 0.04f));
            Rect beam = new(center - size * 0.5f, size);
            count = Physics2D.OverlapBox(center, size, 0f, filter, actors);
            for (int i = 0; i < count; i++)
                if (actors[i].attachedRigidbody != null && actors[i].attachedRigidbody.TryGetComponent<LevelProgressController>(out var progress)
                    && progress.HurtArea.Overlaps(beam))
                    progress.ReceiveHazard(CharacterHazardKind.Electricity);
        }
    }
}
