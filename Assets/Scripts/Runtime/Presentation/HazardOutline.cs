using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;

namespace OverMyDeadBody
{
    // Presentation only: reads the obstacle's pose and enabled state, never changes its hitbox.
    [DisallowMultipleComponent]
    public sealed class HazardOutline : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float width = 0.065f;
        [SerializeField] private bool pulse;

        private const float PulsePeriod = 1.2f;

        private sealed class Outline
        {
            public SpriteRenderer source;
            public GameObject root;
            public Mesh mesh;
            public MeshRenderer renderer;
            public readonly MaterialPropertyBlock properties = new();
            public readonly Vector3[] vertices = new Vector3[4];
            public Vector2 lastMin = new(float.NaN, float.NaN), lastMax;
        }

        private readonly List<Outline> outlines = new();
        private Behaviour owner;
        private Collider2D hitbox;
        private Color neutralColour;
        private bool followHitbox;
        private bool useHitboxShape;
        private float lethalBottom;
        private Material material;

        public bool Suppressed { get; set; }

        public static HazardOutline Attach(Behaviour owner, Collider2D hitbox, Color neutralColour,
            bool followHitbox = true, SpriteRenderer visual = null, bool pulse = false,
            bool includeAnimatedVisual = false, float lethalBottom = 0f)
        {
            if (owner.TryGetComponent<HazardOutline>(out var existing))
            {
                existing.pulse = pulse;
                return existing;
            }

            SpriteRenderer[] sources = visual != null
                ? new[] { visual }
                : owner.GetComponentsInChildren<SpriteRenderer>(true);
            var effect = owner.gameObject.AddComponent<HazardOutline>();
            effect.owner = owner;
            effect.hitbox = hitbox;
            effect.neutralColour = neutralColour;
            effect.followHitbox = followHitbox;
            effect.pulse = pulse;
            effect.lethalBottom = lethalBottom;
            effect.material = Resources.Load<Material>("Presentation/Hazard Outline");
            if (effect.material == null)
            {
                effect.enabled = false;
                return effect;
            }

            bool hasAnimatedVisual = false;
            foreach (var source in sources)
            {
                if ((!source.enabled && source != visual) || source.sprite == null) continue;
                if (!includeAnimatedVisual && source.TryGetComponent<StageSpriteLoop>(out _)) hasAnimatedVisual = true;
                else effect.Create(source, source.transform);
            }

            // Some reference rooms bake glass into the room painting and disable its separate sprite.
            // Mark the real danger area there, rather than outlining the entire room painting.
            effect.useHitboxShape = effect.outlines.Count == 0 && !hasAnimatedVisual && hitbox != null;
            if (effect.useHitboxShape) effect.Create(null, hitbox.transform);
            if (effect.outlines.Count == 0) effect.enabled = false;
            effect.LateUpdate();
            return effect;
        }

        private void Create(SpriteRenderer source, Transform parent)
        {
            var root = new GameObject("Hazard Outline") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;
            var mesh = new Mesh { name = "Hazard Outline Quad", hideFlags = HideFlags.DontSave };
            mesh.vertices = new Vector3[4];
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            outlines.Add(new Outline { source = source, root = root, mesh = mesh, renderer = renderer });
        }

        private void LateUpdate()
        {
            bool dangerous = !Suppressed && owner != null && owner.isActiveAndEnabled &&
                (!followHitbox || (hitbox != null && hitbox.enabled));
            // All danger outlines share the same clock, including newly enabled obstacles.
            bool blinkOn = !pulse || Mathf.Repeat(Time.time / PulsePeriod, 1f) < 0.5f;
            foreach (var outline in outlines)
            {
                var source = outline.source;
                bool visible = dangerous && blinkOn && (useHitboxShape ||
                    (source != null && source.enabled && !source.forceRenderingOff && source.sprite != null && source.color.a > 0f));
                outline.root.SetActive(visible);
                if (!visible) continue;

                Vector2 size, center;
                Vector4 uv = new(0f, 0f, 1f, 1f);
                float clipTop = 10f;
                if (useHitboxShape)
                {
                    if (hitbox is BoxCollider2D box)
                    {
                        size = box.size;
                        center = box.offset;
                    }
                    else
                    {
                        size = hitbox.transform.InverseTransformVector(hitbox.bounds.size);
                        center = hitbox.transform.InverseTransformPoint(hitbox.bounds.center);
                    }
                    outline.renderer.sortingOrder = 12;
                }
                else
                {
                    Sprite sprite = source.sprite;
                    size = source.drawMode == SpriteDrawMode.Simple
                        ? sprite.rect.size / sprite.pixelsPerUnit : source.size;
                    center = Vector2.Scale(Vector2.one * 0.5f - sprite.pivot / sprite.rect.size, size);
                    uv = DataUtility.GetOuterUV(sprite);
                    if (source.flipX) { center.x = -center.x; (uv.x, uv.z) = (uv.z, uv.x); }
                    if (source.flipY) { center.y = -center.y; (uv.y, uv.w) = (uv.w, uv.y); }
                    outline.renderer.sortingLayerID = source.sortingLayerID;
                    outline.renderer.sortingOrder = source.sortingOrder + 1;
                    outline.renderer.forceRenderingOff = source.forceRenderingOff;
                    outline.properties.SetTexture("_MainTex", sprite.texture);
                    outline.properties.SetColor("_SourceTint", source.color);
                    if (lethalBottom > 0f && hitbox != null)
                    {
                        Bounds bounds = hitbox.bounds;
                        var top = new Vector3(bounds.center.x, bounds.min.y + lethalBottom, bounds.center.z);
                        float localTop = outline.root.transform.InverseTransformPoint(top).y;
                        clipTop = (localTop - center.y) / size.y + 0.5f;
                    }
                }

                Vector3 scale = outline.root.transform.lossyScale;
                Vector2 border = new(width / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
                    width / Mathf.Max(0.001f, Mathf.Abs(scale.y)));
                Vector2 padding = border * 1.65f;
                Vector2 min = center - size * 0.5f - padding;
                Vector2 max = center + size * 0.5f + padding;
                if (min != outline.lastMin || max != outline.lastMax)
                {
                    outline.vertices[0] = new Vector3(min.x, min.y);
                    outline.vertices[1] = new Vector3(max.x, min.y);
                    outline.vertices[2] = new Vector3(max.x, max.y);
                    outline.vertices[3] = new Vector3(min.x, max.y);
                    outline.mesh.vertices = outline.vertices;
                    outline.mesh.RecalculateBounds();
                    outline.lastMin = min;
                    outline.lastMax = max;
                }
                outline.properties.SetVector("_UvRect", uv);
                outline.properties.SetFloat("_ClipTop", clipTop);
                outline.properties.SetVector("_Padding", new Vector4(padding.x / size.x, padding.y / size.y));
                outline.properties.SetVector("_Radius", new Vector4(border.x / size.x, border.y / size.y));
                outline.properties.SetColor("_NeutralColour", neutralColour);
                outline.properties.SetFloat("_Brightness", GameBrightness.AlertBrightness);
                outline.properties.SetFloat("_SolidShape", useHitboxShape ? 1f : 0f);
                outline.renderer.SetPropertyBlock(outline.properties);
            }
        }

        private void OnDisable()
        {
            foreach (var outline in outlines)
                if (outline.root != null) outline.root.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (var outline in outlines)
            {
                if (outline.root != null) Destroy(outline.root);
                if (outline.mesh != null) Destroy(outline.mesh);
            }
            outlines.Clear();
        }
    }
}
