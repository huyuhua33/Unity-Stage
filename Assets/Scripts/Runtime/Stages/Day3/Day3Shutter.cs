using System;
using UnityEngine;

namespace OverMyDeadBody
{
    // Web 'Z': a steel shutter drops from its housing to the floor below on the room's beat. Hanging, it is a wall for the
    // character (and stops his head); coming down on him it kills. Bodies, chairs and guards take no notice of it.
    [DisallowMultipleComponent]
    public sealed class Day3Shutter : MonoBehaviour
    {
        public const float Drop = 0.16f, Lift = 0.3f, Warn = 0.4f;
        // Only the falling bottom edge crushes; the hanging steel is just a wall, so outline the edge alone.
        private const float CrushEdge = 0.4f;
        [SerializeField] private float open = 1.4f, shut = 0.9f, offset;
        [SerializeField, Tooltip("Housing bottom to the first solid tile below.")] private float reach = 1f;
        [SerializeField] private BoxCollider2D slab;
        [SerializeField] private SpriteRenderer steel, warnLight;
        [SerializeField] private SpriteRenderer frameVisual;
        [SerializeField] private Sprite restFrame;
        [SerializeField] private Sprite[] extensionFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] closedFrames = Array.Empty<Sprite>();
        private float clock;
        private HazardOutline outline;
        private readonly Collider2D[] hits = new Collider2D[8];
        private ContactFilter2D filter;
        public static readonly System.Collections.Generic.List<Day3Shutter> Active = new();
        public Collider2D Slab => slab;
        public float TimeUntilClosing => Mathf.Max(0f, open - Phase);
        private float Phase => Mathf.Repeat(clock + offset, open + Drop + shut + Lift);

        private void Awake() { filter.useTriggers = false; ResetShutter(); }
        private void Start()
        {
            outline = HazardOutline.Attach(this, slab, new Color(0.6f, 0.75f, 1f),
                visual: frameVisual != null ? frameVisual : steel, lethalBottom: CrushEdge);
            Apply();
        }
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);
        public void ResetShutter() { clock = 0f; Apply(); }

        private void FixedUpdate()
        {
            clock += Time.fixedDeltaTime;
            Apply();
            if (!slab.enabled) return;
            // Web hurt box: the body shrunk 6 px a side and 6 px off the top.
            int count = Physics2D.OverlapBox(slab.bounds.center, slab.bounds.size, 0f, filter, hits);
            for (int i = 0; i < count; i++)
            {
                Rigidbody2D rb = hits[i].attachedRigidbody;
                if (rb == null || !rb.TryGetComponent<LevelProgressController>(out var progress)) continue;
                Bounds b = hits[i].bounds, s = slab.bounds;
                float inset = 6f / 64f;
                if (b.min.x + inset < s.max.x && b.max.x - inset > s.min.x && b.min.y < s.max.y && b.max.y - inset > s.min.y)
                    progress.ReceiveHazard(CharacterHazardKind.Generic);
            }
        }

        private void Apply()
        {
            float t = Phase;
            float down = t < open ? 0f : t < open + Drop ? (t - open) / Drop : t < open + Drop + shut ? 1f : 1f - (t - open - Drop - shut) / Lift;
            float height = reach * down;
            slab.enabled = height > 0.001f;
            slab.size = new Vector2(slab.size.x, Mathf.Max(0.001f, height));
            slab.offset = new Vector2(0f, -height * 0.5f);
            if (outline != null) outline.Suppressed = !(t >= open && t < open + Drop);
            if (frameVisual != null)
            {
                Sprite frame = t < open ? restFrame : t >= open + Drop && t < open + Drop + shut
                    ? closedFrames[Mathf.FloorToInt((t - open - Drop) * 10f) % closedFrames.Length]
                    : extensionFrames[Mathf.RoundToInt(Mathf.Clamp01(down) * (extensionFrames.Length - 1))];
                frameVisual.sprite = frame;
                // The PNG imports trim transparent pixels. Restore each frame's top-center anchor.
                Vector2 origin = new(frame.texture.width * 0.5f, frame.texture.height);
                frameVisual.transform.localPosition = (frame.rect.position + frame.pivot - origin) / 64f;
                return;
            }
            steel.enabled = slab.enabled;
            steel.size = new Vector2(steel.size.x, Mathf.Max(0.001f, height));
            steel.transform.localPosition = new Vector3(0f, -height * 0.5f, 0f);
            bool warn = t < open && t > open - Warn;
            warnLight.color = warn && Mathf.Repeat(t * 8f, 1f) < 0.5f ? new Color(1f, 0.3f, 0.3f) : new Color(0.55f, 0.6f, 0.68f);
        }
    }
}
