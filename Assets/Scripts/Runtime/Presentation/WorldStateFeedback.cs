using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody.Abilities
{
    // Reads committed character/world state. Never changes terrain, collision, timers or the camera.
    [DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
    public sealed class WorldStateFeedback : MonoBehaviour
    {
        [SerializeField, HideInInspector] private CharacterAbilityController character;
        [SerializeField] private WorldStateFrame frame;
        [SerializeField] private Material outlineMaterial;
        [SerializeField, Range(0f, 1f)] private float intensity = 1f;
        [SerializeField] private bool reducedMotion;

        private static readonly Color Sober = new(0.32f, 0.91f, 1f);
        private static readonly Color Drunk = new(0.94f, 0.38f, 1f);
        private static readonly Color Waiting = new(1f, 0.77f, 0.28f);
        private const float TransitionSeconds = 0.15f;
        private readonly List<TerrainOutline> terrain = new();
        private GameplayHud hud;
        private CharacterAbilityController bound;
        private int lastWorld;
        private float transitionRemaining;
        private bool hadPending;

        internal bool ShowInactiveTerrain { get; set; }

        private void OnEnable()
        {
            if (TryGetComponent(out hud)) hud.CharacterChanged += Observe;
            Observe(ResolveCharacter());
        }

        // Scan again after all scene terrain observers have initialized.
        private void Start() => Observe(ResolveCharacter());

        private CharacterAbilityController ResolveCharacter()
        {
            if (hud != null) return hud.Character;
            return character != null ? character : LevelWorldState.FindSceneCharacter(gameObject.scene);
        }

        public void BindTarget(CharacterAbilityController target)
        {
            if (TryGetComponent<GameplayHud>(out var host))
            {
                var previous = host.Character;
                host.BindTarget(target);
                if (ReferenceEquals(previous, host.Character)) Observe(host.Character);
                return;
            }
            character = target;
            Observe(target);
        }

        private void Observe(CharacterAbilityController target)
        {
            Unsubscribe();
            transitionRemaining = 0f;
            if (isActiveAndEnabled && target != null)
            {
                bound = target;
                lastWorld = bound.WorldGrade;
                hadPending = bound.IsWorldPending;
                bound.WorldStageChanged += OnWorldChanged;
                bound.RuntimeReset += Clear;
                if (outlineMaterial != null)
                {
                    foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                    foreach (var source in root.GetComponentsInChildren<WorldStageObject>(true))
                        if (source.Character == bound && source.Content != null)
                            terrain.Add(new TerrainOutline(source, outlineMaterial));
                }
            }
            RefreshFrame();
        }

        private void Unsubscribe()
        {
            if (bound != null)
            {
                bound.WorldStageChanged -= OnWorldChanged;
                bound.RuntimeReset -= Clear;
            }
            bound = null;
            foreach (var outline in terrain) outline.Dispose();
            terrain.Clear();
        }

        private void OnDisable()
        {
            if (hud != null) hud.CharacterChanged -= Observe;
            Unsubscribe();
            RefreshFrame();
        }

        private void OnWorldChanged(int grade)
        {
            if (lastWorld == grade) return;
            lastWorld = grade;
            transitionRemaining = TransitionSeconds;
        }

        private void Clear()
        {
            lastWorld = bound.WorldGrade;
            transitionRemaining = 0f;
            hadPending = bound.IsWorldPending;
            foreach (var outline in terrain) outline.Clear();
            RefreshFrame();
        }

        private void LateUpdate()
        {
            if (bound == null)
            {
                RefreshFrame();
                return;
            }

            float dt = Time.deltaTime;
            transitionRemaining = Mathf.Max(0f, transitionRemaining - dt);
            bool pending = bound.IsWorldPending;
            // Safe materialisation may finish after the world grade has already committed.
            if (hadPending && !pending) transitionRemaining = TransitionSeconds;
            hadPending = pending;
            RefreshFrame();
            if (terrain.Count == 0) return;
            Camera viewCamera = Camera.main;
            foreach (var outline in terrain)
                outline.Tick(bound, viewCamera, dt, intensity, reducedMotion || GameFeel.ReducedMotion, ShowInactiveTerrain);
        }

        private void RefreshFrame()
        {
            if (frame == null) return;
            frame.enabled = bound != null && intensity > 0f;
            if (!frame.enabled) return;

            bool pending = bound.IsWorldPending;
            Color tint = pending ? Waiting : bound.WorldGrade == 0 ? Sober : Drunk;
            float pulse = reducedMotion || GameFeel.ReducedMotion ? 0f : transitionRemaining / TransitionSeconds;
            tint.a = (pending ? 0.75f : 0.5f + 0.35f * pulse) * intensity;
            frame.color = tint;
        }

        // One observer can own many separate tiles. Outlines follow each solid's transform,
        // remain outside the toggled Content, and never introduce duplicate collision.
        private sealed class TerrainOutline
        {
            private readonly WorldStageObject source;
            private readonly Material material;
            private readonly BoxCollider2D[] boxes;
            private readonly List<(BoxCollider2D box, LineRenderer line)> lines = new();
            private Transform root;
            private float changeRemaining;

            public TerrainOutline(WorldStageObject source, Material material)
            {
                this.source = source;
                this.material = material;
                boxes = source.Content.GetComponentsInChildren<BoxCollider2D>(true);
                source.VisibilityChanged += OnVisibilityChanged;
            }

            private void OnVisibilityChanged(bool visible) => changeRemaining = 0.85f;
            public void Clear() => changeRemaining = 0f;

            public void Tick(CharacterAbilityController actor, Camera viewCamera, float dt, float intensity,
                bool reducedMotion, bool showInactiveTerrain)
            {
                changeRemaining = Mathf.Max(0f, changeRemaining - dt);
                if (source == null || source.Content == null) return;
                bool active = source.isActiveAndEnabled && source.Character == actor;
                bool visible = active && source.Content.activeSelf;
                bool waiting = source.ShowOutline && active && (source.IsDeferred || (actor.IsWorldDelayPending &&
                    source.IsVisibleAtGrade(actor.NextWorldGrade) != visible));
                float flash = reducedMotion ? 0f : changeRemaining / 0.85f;
                bool floorPreview = showInactiveTerrain && active && !visible && !waiting;
                float alpha = 0f;
                if (floorPreview) alpha = 0.55f;
                else if (active && source.ShowOutline)
                    alpha = source.IsDeferred ? 0.9f : waiting ? 0.5f : visible ? 0.48f : flash * 0.7f;
                if (alpha <= 0f || intensity <= 0f || !IsInView(viewCamera))
                {
                    if (root != null) root.gameObject.SetActive(false);
                    return;
                }
                if (root == null) Build();
                if (root == null) return;
                root.gameObject.SetActive(true);
                Color color = waiting ? Waiting : source.IsVisibleAtGrade(0) ? Sober : Drunk;
                color.a = (floorPreview ? alpha : Mathf.Clamp01(alpha + flash * 0.45f)) * intensity;
                foreach (var (box, line) in lines)
                {
                    if (box == null) { line.enabled = false; continue; }
                    line.startColor = line.endColor = color;
                    Vector2 half = box.size * 0.5f;
                    Vector2 center = box.offset;
                    if (floorPreview)
                    {
                        line.loop = false;
                        line.positionCount = 2;
                        line.widthMultiplier = 0.045f;
                        line.SetPosition(0, box.transform.TransformPoint(center + new Vector2(-half.x, half.y)));
                        line.SetPosition(1, box.transform.TransformPoint(center + half));
                        continue;
                    }
                    // A disappearing ledge opens along its top edge; an incoming one has a complete rim.
                    bool opening = waiting && visible;
                    line.loop = !opening;
                    line.positionCount = 4;
                    line.widthMultiplier = (waiting && !visible ? 0.065f : 0.035f) + flash * 0.025f;
                    line.SetPosition(0, box.transform.TransformPoint(center + new Vector2(-half.x, half.y)));
                    line.SetPosition(1, box.transform.TransformPoint(center + new Vector2(-half.x, -half.y)));
                    line.SetPosition(2, box.transform.TransformPoint(center + new Vector2(half.x, -half.y)));
                    line.SetPosition(3, box.transform.TransformPoint(center + new Vector2(half.x, half.y)));
                }
            }

            private bool IsInView(Camera camera)
            {
                if (camera == null || !camera.orthographic) return true;
                Vector3 view = camera.transform.position;
                float height = camera.orthographicSize + 0.5f;
                float width = camera.orthographicSize * camera.aspect + 0.5f;
                foreach (var box in boxes)
                {
                    if (box == null || box.isTrigger) continue;
                    Vector3 center = box.transform.TransformPoint(box.offset);
                    Vector3 scale = box.transform.lossyScale;
                    // Circumscribed radius also covers rotated platforms.
                    float radius = Vector2.Scale(box.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y))).magnitude * 0.5f;
                    if (Mathf.Abs(center.x - view.x) <= width + radius && Mathf.Abs(center.y - view.y) <= height + radius) return true;
                }
                return false;
            }

            private void Build()
            {
                if (material == null) return;
                var go = new GameObject("Changing Terrain Outline");
                SceneManager.MoveGameObjectToScene(go, source.gameObject.scene);
                root = go.transform;
                root.SetParent(source.transform, false);
                var visuals = source.Content.GetComponentsInChildren<SpriteRenderer>(true);
                int order = 5, layer = 0;
                foreach (var visual in visuals)
                    if (visual.sortingOrder >= order) { order = visual.sortingOrder + 1; layer = visual.sortingLayerID; }
                foreach (var box in boxes)
                {
                    if (box.isTrigger) continue;
                    var lineObject = new GameObject("Terrain Edge");
                    SceneManager.MoveGameObjectToScene(lineObject, source.gameObject.scene);
                    lineObject.transform.SetParent(root, false);
                    var line = lineObject.AddComponent<LineRenderer>();
                    line.sharedMaterial = material;
                    line.useWorldSpace = true;
                    line.loop = true;
                    line.positionCount = 4;
                    line.numCornerVertices = 2;
                    line.numCapVertices = 2;
                    line.sortingLayerID = layer;
                    line.sortingOrder = order;
                    lines.Add((box, line));
                }
            }

            public void Dispose()
            {
                if (source != null) source.VisibilityChanged -= OnVisibilityChanged;
                if (root != null) Object.Destroy(root.gameObject);
            }
        }
    }
}
