using UnityEngine;

namespace OverMyDeadBody
{
    // The original renderer stays reserved for a collectible can. A second sprite
    // follows its artwork and bobbing transform while the pickup is unavailable.
    internal sealed class BottleRefillVisual
    {
        private static readonly int Fill = Shader.PropertyToID("_Fill");
        private static readonly int Glint = Shader.PropertyToID("_Glint");
        private const float GlintSeconds = 0.25f;
        private static Material material;

        private readonly SpriteRenderer source;
        private readonly MaterialPropertyBlock properties = new();
        private SpriteRenderer overlay;
        private bool wasUnavailable;
        private float glintUntil;

        internal BottleRefillVisual(SpriteRenderer source) => this.source = source;

        internal void Draw(bool unavailable, float progress)
        {
            if (source == null || source.sprite == null) return;
            if (wasUnavailable && !unavailable && !GameFeel.ReducedMotion)
                glintUntil = Time.time + GlintSeconds;
            wasUnavailable = unavailable;

            if (!unavailable && Time.time >= glintUntil)
            {
                if (overlay != null && overlay.enabled) overlay.enabled = false;
                return;
            }

            if (overlay == null)
            {
                if (material == null) material = Resources.Load<Material>("Presentation/Beer Refill");
                var picture = new GameObject("Beer Refill", typeof(SpriteRenderer));
                picture.transform.SetParent(source.transform, false);
                overlay = picture.GetComponent<SpriteRenderer>();
                overlay.sharedMaterial = material;
                overlay.sprite = source.sprite;
                overlay.sortingLayerID = source.sortingLayerID;
                overlay.sortingOrder = source.sortingOrder + 1;
                overlay.flipX = source.flipX;
                overlay.flipY = source.flipY;
            }

            overlay.enabled = true;
            properties.SetFloat(Fill, progress);
            properties.SetFloat(Glint, unavailable ? 0f : (glintUntil - Time.time) / GlintSeconds);
            overlay.SetPropertyBlock(properties);
        }
    }
}
