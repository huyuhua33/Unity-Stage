using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;

namespace OverMyDeadBody
{
    // Presentation only: reads the obstacle's pose and enabled state, never changes its hitbox.
    [DisallowMultipleComponent]
    public sealed class HazardOutline : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float width = 0.053f;
        private const float MinimumRadiusPixels = 3.6f;
        private static Camera gameplayCamera;
        private float flowPhase;
        private float spriteEnd;
        private float flowSpeed;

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
        private bool useHitboxShape;
        private Material material;

        public static HazardOutline Attach(Behaviour owner, Collider2D hitbox,
            SpriteRenderer visual = null, float spriteEnd = 1f, float flowSpeed = 1f)
        {
            if (owner.TryGetComponent<HazardOutline>(out var existing)) return existing;

            var effect = owner.gameObject.AddComponent<HazardOutline>();
            effect.owner = owner;
            effect.hitbox = hitbox;
            effect.spriteEnd = spriteEnd;
            effect.flowSpeed = flowSpeed;
            effect.flowPhase = Mathf.Repeat(owner.transform.position.x * 0.173f + owner.transform.position.y * 0.317f, 1f);
            effect.material = Resources.Load<Material>("Presentation/Hazard Outline");
            if (effect.material == null)
            {
                effect.enabled = false;
                return effect;
            }

            SpriteRenderer[] sources = visual != null
                ? new[] { visual }
                : owner.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (var source in sources)
                if ((source.enabled || source == visual) && source.sprite != null) effect.Create(source, source.transform);

            // Some reference rooms bake glass into the room painting and disable its separate sprite.
            // Mark the real danger area there, rather than outlining the entire room painting.
            effect.useHitboxShape = effect.outlines.Count == 0 && hitbox != null;
            if (effect.useHitboxShape) effect.Create(null, hitbox.transform);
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
            if (gameplayCamera == null || !gameplayCamera.isActiveAndEnabled) gameplayCamera = Camera.main;
            float radius = width;
            if (gameplayCamera != null && gameplayCamera.orthographic && gameplayCamera.pixelHeight > 0)
                radius = Mathf.Max(width, MinimumRadiusPixels * 2f * gameplayCamera.orthographicSize / gameplayCamera.pixelHeight);
            bool dangerous = owner != null && owner.isActiveAndEnabled && hitbox != null && hitbox.isActiveAndEnabled;
            foreach (var outline in outlines)
            {
                var source = outline.source;
                bool visible = dangerous && (useHitboxShape ||
                    (source != null && source.enabled && !source.forceRenderingOff && source.sprite != null && source.color.a > 0f));
                outline.root.SetActive(visible);
                if (!visible) continue;

                Vector2 size, center;
                Vector4 uv = new(0f, 0f, 1f, 1f);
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
                }

                Vector3 scale = outline.root.transform.lossyScale;
                Vector2 border = new(radius / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
                    radius / Mathf.Max(0.001f, Mathf.Abs(scale.y)));
                // Maximum red stroke (1.34), black keyline (0.38) and attached bubble (1.45).
                Vector2 padding = border * 3.25f;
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
                outline.properties.SetVector("_Padding", new Vector4(padding.x / size.x, padding.y / size.y));
                outline.properties.SetVector("_Radius", new Vector4(border.x / size.x, border.y / size.y, radius, 0f));
                outline.properties.SetFloat("_Brightness", GameBrightness.AlertBrightness);
                outline.properties.SetVector("_Flow", new Vector4(flowPhase, spriteEnd, source != null && source.flipX ? 1f : 0f, flowSpeed));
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
