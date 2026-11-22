using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OverMyDeadBody.Abilities
{
    // Reads committed character/world state. Never changes terrain, collision, timers or the camera.
    [DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
    public sealed class WorldStateFeedback : MonoBehaviour
    {
        [SerializeField] private Font font;
        [SerializeField] private Material outlineMaterial;
        [SerializeField, Range(0f, 1f)] private float intensity = 1f;
        [SerializeField] private bool reducedMotion;
        [SerializeField, Min(0f)] private float topInset = 26f;

        private static readonly Color Sober = new(0.32f, 0.91f, 1f);
        private static readonly Color Drunk = new(0.94f, 0.38f, 1f);
        private static readonly Color Waiting = new(1f, 0.77f, 0.28f);
        private const float TransitionSeconds = 0.15f;
        private readonly List<TerrainOutline> terrain = new();
        private CharacterAbilityController character;
        private RectTransform screen;
        private Image wash, badge, notice;
        private readonly Image[] edges = new Image[4];
        private Text stateLabel, noticeLabel;
        private float uiScale = 1f;
        private int lastWorld;
        private float transitionRemaining;
        private bool hadPending;

        private void OnEnable()
        {
            BuildScreen();
            screen.gameObject.SetActive(true);
            if (character == null) BindTarget(LevelWorldState.FindSceneCharacter(gameObject.scene));
            else BindTarget(character);
        }

        private void Start()
        {
            // All scene observers have now completed Awake/OnEnable, including inactive room content.
            BindTarget(character != null ? character : LevelWorldState.FindSceneCharacter(gameObject.scene));
        }

        public void BindTarget(CharacterAbilityController target)
        {
            Unsubscribe();
            character = target;
            transitionRemaining = 0f;
            if (!isActiveAndEnabled || character == null) return;
            lastWorld = character.WorldGrade;
            hadPending = character.IsWorldPending;
            character.WorldStageChanged += OnWorldChanged;
            character.RuntimeReset += Clear;
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (var source in root.GetComponentsInChildren<WorldStageObject>(true))
                if (source.Character == character && source.Content != null)
                    terrain.Add(new TerrainOutline(source, outlineMaterial));
        }

        private void Unsubscribe()
        {
            if (character != null)
            {
                character.WorldStageChanged -= OnWorldChanged;
                character.RuntimeReset -= Clear;
            }
            foreach (var outline in terrain) outline.Dispose();
            terrain.Clear();
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (screen != null) screen.gameObject.SetActive(false);
        }

        private void OnWorldChanged(int grade)
        {
            if (lastWorld == grade) return;
            lastWorld = grade;
            transitionRemaining = TransitionSeconds;
        }

        private void Clear()
        {
            lastWorld = character != null ? character.WorldGrade : 0;
            transitionRemaining = 0f;
            hadPending = false;
            foreach (var outline in terrain) outline.Clear();
        }

        private void LateUpdate()
        {
            if (screen == null) return;
            screen.gameObject.SetActive(character != null && intensity > 0f);
            if (character == null) return;

            float dt = Time.deltaTime;
            transitionRemaining = Mathf.Max(0f, transitionRemaining - dt);
            bool pending = character.IsWorldPending;
            // Safe materialisation may finish after the world grade has already committed.
            if (hadPending && !pending) transitionRemaining = TransitionSeconds;
            hadPending = pending;
            Color worldColor = character.WorldGrade == 0 ? Sober : Drunk;
            Color cueColor = pending ? Waiting : worldColor;
            float pulse = reducedMotion ? 0f : Mathf.Clamp01(transitionRemaining / TransitionSeconds);
            float breathing = reducedMotion ? 1f : 0.8f + 0.2f * Mathf.Sin(Time.time * 4f);
            wash.color = Alpha(worldColor, ((character.WorldGrade > 0 ? 0.065f + 0.012f * (character.WorldGrade - 1) : 0f) + pulse * 0.13f) * intensity);
            foreach (Image edge in edges) edge.color = Alpha(cueColor, (pending ? 0.65f * breathing : 0.35f + pulse * 0.45f) * intensity);
            badge.color = new Color(0.035f, 0.025f, 0.09f, 0.9f);
            stateLabel.color = worldColor;
            stateLabel.text = "世界 · " + StateName(character.WorldGrade);
            notice.gameObject.SetActive(pending || transitionRemaining > 0f);
            if (pending)
            {
                noticeLabel.color = Waiting;
                noticeLabel.text = character.IsWorldDelayPending
                    ? "世界即將改變\n" + (terrain.Count > 0 ? "留意發光地形的出現與消失" : "酒意正在改變眼前的景色")
                    : "地形等待安全出現\n離開發光區域後完成切換";
            }
            else
            {
                noticeLabel.color = worldColor;
                noticeLabel.text = (character.WorldGrade == 0 ? "清醒世界已恢復" : StateName(character.WorldGrade) + "世界已展開")
                    + "\n" + (terrain.Count > 0 ? "地形切換完成" : "視野色調已切換");
            }
            Camera viewCamera = Camera.main;
            foreach (var outline in terrain)
                outline.Tick(character, viewCamera, dt, intensity, reducedMotion);
        }

        private static string StateName(int grade) => grade == 0 ? "清醒" : grade == 1 ? "微醺" : grade == 2 ? "酒醉" : "大醉";
        private static Color Alpha(Color color, float alpha) { color.a = alpha; return color; }

        private void BuildScreen()
        {
            if (screen != null) return;
            screen = Rect("World Change Feedback", transform);
            screen.SetAsFirstSibling();
            if (TryGetComponent<CanvasScaler>(out var scaler) && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                uiScale = scaler.referenceResolution.x / 1920f;
            wash = Panel("World Colour", screen, Vector2.zero, Vector2.one);
            edges[0] = Panel("Top Edge", screen, new Vector2(0f, 1f), Vector2.one);
            edges[1] = Panel("Bottom Edge", screen, Vector2.zero, new Vector2(1f, 0f));
            edges[2] = Panel("Left Edge", screen, Vector2.zero, new Vector2(0f, 1f));
            edges[3] = Panel("Right Edge", screen, new Vector2(1f, 0f), Vector2.one);
            for (int i = 0; i < edges.Length; i++)
            {
                edges[i].rectTransform.sizeDelta = (i < 2 ? new Vector2(0f, 5f) : new Vector2(5f, 0f)) * uiScale;
                edges[i].rectTransform.pivot = i == 0 ? Vector2.up : i == 3 ? Vector2.right : Vector2.zero;
            }
            badge = Card("World State", new Vector2(360f, 62f), new Vector2(-26f, -topInset));
            stateLabel = Label("State", badge.transform, 30);
            notice = Card("World Change Notice", new Vector2(480f, 110f), new Vector2(-26f, -topInset - 74f));
            notice.color = new Color(0.035f, 0.025f, 0.09f, 0.9f);
            noticeLabel = Label("Notice", notice.transform, 27);
            notice.gameObject.SetActive(false);
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Panel(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = min; rect.anchorMax = max;
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private Image Card(string name, Vector2 size, Vector2 position)
        {
            var panel = Panel(name, screen, Vector2.one, Vector2.one);
            panel.rectTransform.pivot = Vector2.one;
            panel.rectTransform.sizeDelta = size * uiScale;
            panel.rectTransform.anchoredPosition = position * uiScale;
            return panel;
        }

        private Text Label(string name, Transform parent, int size)
        {
            var rect = Rect(name, parent);
            rect.offsetMin = new Vector2(16f, 6f) * uiScale;
            rect.offsetMax = new Vector2(-16f, -6f) * uiScale;
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = Mathf.Max(12, Mathf.RoundToInt(size * uiScale));
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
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

            public void Tick(CharacterAbilityController actor, Camera viewCamera, float dt, float intensity, bool reducedMotion)
            {
                changeRemaining = Mathf.Max(0f, changeRemaining - dt);
                if (source == null || source.Content == null) return;
                bool active = source.isActiveAndEnabled && source.Character == actor;
                bool visible = active && source.Content.activeSelf;
                bool waiting = active && (actor.IsWorldDelayPending || source.IsDeferred);
                float flash = reducedMotion ? 0f : changeRemaining / 0.85f;
                float alpha = !active ? 0f : source.IsDeferred ? 0.9f : waiting ? 0.5f : visible ? 0.48f : flash * 0.7f;
                if (alpha <= 0f || intensity <= 0f || !IsInView(viewCamera))
                {
                    if (root != null) root.gameObject.SetActive(false);
                    return;
                }
                if (root == null) Build();
                if (root == null) return;
                root.gameObject.SetActive(true);
                Color color = waiting ? Waiting : source.IsVisibleAtGrade(0) ? Sober : Drunk;
                color.a = Mathf.Clamp01(alpha + flash * 0.45f) * intensity;
                foreach (var (box, line) in lines)
                {
                    if (box == null) { line.enabled = false; continue; }
                    line.startColor = line.endColor = color;
                    line.widthMultiplier = 0.035f + flash * 0.025f;
                    Vector2 half = box.size * 0.5f;
                    Vector2 center = box.offset;
                    line.SetPosition(0, box.transform.TransformPoint(center + new Vector2(-half.x, -half.y)));
                    line.SetPosition(1, box.transform.TransformPoint(center + new Vector2(-half.x, half.y)));
                    line.SetPosition(2, box.transform.TransformPoint(center + new Vector2(half.x, half.y)));
                    line.SetPosition(3, box.transform.TransformPoint(center + new Vector2(half.x, -half.y)));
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
