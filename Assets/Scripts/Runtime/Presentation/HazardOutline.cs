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
        // Art reaching this far above its hitbox (world units) is mostly harmless rigging: clip the outline there.
        private const float HarmlessOverhang = 1.5f, ClipMargin = 0.3f;
        private static Camera gameplayCamera;
        // Movement only reads as urgent near the player: a robot patrolling across the room stays at idle brightness.
        private const float NearPlayer = 3f, FarFromPlayer = 6f;
        private static Transform player;
        private static int playerLookupFrame = -1000;
        private float flowPhase;
        private float spriteEnd;
        private float flowSpeed;
        // > 0: only this many world units at the bottom of the art kill (a shutter's leading edge).
        private float lethalBottom;
        // Urgency: 1 right after the hazard switches on, or while it moves (falling, closing, rolling).
        private float urgency, flash;
        private bool wasDangerous = true;
        private Vector3 lastCenter;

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
            SpriteRenderer visual = null, float spriteEnd = 1f, float flowSpeed = 1f, float lethalBottom = 0f)
        {
            if (owner.TryGetComponent<HazardOutline>(out var existing)) return existing;

            var effect = owner.gameObject.AddComponent<HazardOutline>();
            effect.owner = owner;
            effect.hitbox = hitbox;
            effect.spriteEnd = spriteEnd;
            effect.flowSpeed = flowSpeed;
            effect.lethalBottom = lethalBottom;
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
            if (hitbox != null) effect.lastCenter = hitbox.bounds.center;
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
            float dt = Time.deltaTime;
            if (dangerous && !wasDangerous) flash = 1f;
            wasDangerous = dangerous;
            flash = Mathf.MoveTowards(flash, 0f, dt / 0.8f);
            float moving = 0f;
            if (hitbox != null && dt > 0f)
            {
                Vector3 c = hitbox.bounds.center;
                moving = Mathf.InverseLerp(0.4f, 1.5f, (c - lastCenter).magnitude / dt);
                Transform p = Player();
                if (p != null) moving *= 1f - Mathf.InverseLerp(NearPlayer, FarFromPlayer, Vector2.Distance(p.position, hitbox.ClosestPoint(p.position)));
                lastCenter = c;
            }
            urgency = Mathf.Lerp(urgency, Mathf.Max(flash, moving), 1f - Mathf.Exp(-12f * dt));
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
                    float clipTop = 10f;
                    float hitTop = hitbox.bounds.max.y;
                    if (lethalBottom > 0f)
                        clipTop = lethalBottom / Mathf.Max(0.001f, Mathf.Abs(outline.root.transform.lossyScale.y)) / Mathf.Max(0.001f, size.y);
                    else if (source.bounds.max.y - hitTop > HarmlessOverhang)
                    {
                        float localTop = outline.root.transform.InverseTransformPoint(new Vector3(source.bounds.center.x, hitTop + ClipMargin)).y;
                        clipTop = (localTop - (center.y - size.y * 0.5f)) / size.y;
                    }
                    outline.properties.SetFloat("_ClipTop", clipTop);
                }

                Vector3 scale = outline.root.transform.lossyScale;
                Vector2 border = new(radius / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
                    radius / Mathf.Max(0.001f, Mathf.Abs(scale.y)));
                // Include the soft glow beyond the stroke, even at the crest of a bubble.
                Vector2 padding = border * 4.8f;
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
                outline.properties.SetFloat("_Urgency", urgency);
                outline.renderer.SetPropertyBlock(outline.properties);
            }
        }

        private static Transform Player()
        {
            if (player == null && Time.frameCount - playerLookupFrame > 30)
            {
                playerLookupFrame = Time.frameCount;
                var found = FindAnyObjectByType<LevelProgressController>();
                player = found != null ? found.transform : null;
            }
            return player;
        }

        // Let a mechanism announce "about to kill" (e.g. a warning beat) with the same strong halo.
        public void Flash()
        {
            flash = urgency = 1f;
            LateUpdate();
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
