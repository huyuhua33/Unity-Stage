using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    // Presentation-only listener. Pools are allocated once per actor, never once per cast.
    [DefaultExecutionOrder(100), DisallowMultipleComponent, RequireComponent(typeof(CharacterAbilityController))]
    public sealed class CharacterAbilityFx : MonoBehaviour
    {
        [SerializeField] private AbilityFxProfile profile;
        [SerializeField] private AbilityFxPool poolPrefab;
        [SerializeField, Range(0f, 2f)] private float intensity = 1f;
        [SerializeField] private bool showTrails = true;
        [SerializeField] private bool showAfterimages = true;
        [SerializeField, Tooltip("Reduces particle counts and ring size, and disables trails and afterimages.")]
        private bool reducedMotion;
        private bool ReduceEffects => reducedMotion || GameFeel.ReducedMotion;

        private sealed class Ring
        {
            public LineRenderer visual;
            public Vector3 position;
            public Color color;
            public float age, lifetime, radius;
        }
        private sealed class Ghost
        {
            public SpriteRenderer visual;
            public Vector3 position;
            public Color color;
            public float age;
        }
        private readonly Ring[] rings = new Ring[8];
        private readonly Ghost[] ghosts = new Ghost[8];
        private CharacterAbilityController character;
        private SpriteRenderer actorVisual;
        private Transform fxRoot;
        private AbilityFxPool livePool;
        private ParticleSystem particles;
        private TrailRenderer trail;
        private AbilityFxProfile.Style flowStyle;
        private Vector2 flowDirection;
        private Color ghostColor;
        private float flowRemaining, trailRemaining, ghostRemaining, flowBudget, ghostClock;
        private int ringCursor, ghostCursor, lastGrade, lastWorld;
        private const float GhostLifetime = 0.23f;
        private readonly System.Random visualRandom = new();

        public int ReceivedCueCount { get; private set; }
        public string LastCue { get; private set; }
        public AbilityFxPool PoolPrefab => poolPrefab;
        public AbilityFxPool LivePool => livePool;
        public bool HasLiveEffects
        {
            get
            {
                if (particles != null && particles.particleCount > 0) return true;
                if (trail != null && trail.positionCount > 0) return true;
                foreach (Ring ring in rings) if (ring != null && ring.visual.enabled) return true;
                foreach (Ghost ghost in ghosts) if (ghost != null && ghost.visual.enabled) return true;
                return false;
            }
        }

        private void Awake()
        {
            character = GetComponent<CharacterAbilityController>();
            actorVisual = GetComponentInChildren<SpriteRenderer>();
        }
        private void OnEnable()
        {
            // Unity may restore native object references while rebuilding managed wrappers on script reload.
            if (fxRoot != null && rings[0] == null)
            {
                if (livePool != null && livePool.IsValid && profile != null) AttachPool(livePool);
                else
                {
                    Destroy(fxRoot.gameObject);
                    fxRoot = null;
                    particles = null;
                    trail = null;
                }
            }
            lastGrade = character.Grade;
            lastWorld = character.WorldGrade;
            character.FxRequested += Play;
            character.GradeChanged += OnGradeChanged;
            character.WorldStageChanged += OnWorldChanged;
            character.SkillEnded += OnSkillEnded;
            character.RuntimeReset += Clear;
        }
        private void OnDisable()
        {
            character.FxRequested -= Play;
            character.GradeChanged -= OnGradeChanged;
            character.WorldStageChanged -= OnWorldChanged;
            character.SkillEnded -= OnSkillEnded;
            character.RuntimeReset -= Clear;
            Clear();
        }

        private bool EnsurePool()
        {
            if (fxRoot != null) return true;
            if (profile == null || poolPrefab == null || profile.ParticleMaterial == null || profile.RibbonMaterial == null || !poolPrefab.IsValid) return false;
            AttachPool(Instantiate(poolPrefab, transform, false));
            return true;
        }
        private void AttachPool(AbilityFxPool instance)
        {
            livePool = instance;
            livePool.name = "Ability FX Pool";
            fxRoot = livePool.transform;
            livePool.Bind(profile, actorVisual);
            particles = livePool.Sparks;
            trail = livePool.Ribbon;
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i] = new Ring { visual = livePool.Pulses[i] };
                ghosts[i] = new Ghost { visual = livePool.Afterimages[i] };
            }
        }

        private void OnGradeChanged(int grade)
        {
            if (grade == lastGrade) return;
            bool up = grade > lastGrade;
            int shown = up ? grade : lastGrade;
            lastGrade = grade;
            Color? tint = profile != null && profile.TryGradeColor(shown, out Color c) ? c : null;
            Play(new AbilityFxEvent(up ? AbilityFxCues.GradeUp : AbilityFxCues.GradeDown, character.Body.position, Vector2.up), tint);
        }
        private void OnWorldChanged(int grade)
        {
            if (grade == lastWorld) return;
            lastWorld = grade;
            Play(new AbilityFxEvent(AbilityFxCues.WorldShift, character.Body.position, Vector2.zero));
        }
        private void OnSkillEnded(string id, bool cancelled)
        {
            if (cancelled) Clear();
            else
            {
                flowRemaining = trailRemaining = ghostRemaining = 0f;
                if (trail != null) trail.emitting = false;
            }
        }

        // Movement dust (jump, landing). Spreads sideways along the ground and drifts up a little.
        public void PlayDust(Vector2 feet, int count, float speed, Color color)
        {
            if (!isActiveAndEnabled || intensity <= 0f || !EnsurePool()) return;
            if (!particles.isPlaying) particles.Play();
            count = Mathf.Clamp(Mathf.RoundToInt(count * intensity * (ReduceEffects ? 0.35f : 1f)), 0, 16);
            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = feet + new Vector2(side * VisualRange(0.05f, 0.25f), VisualRange(0f, 0.08f)),
                    velocity = new Vector2(side * speed * VisualRange(0.5f, 1.1f), speed * VisualRange(0.1f, 0.4f)),
                    startColor = color,
                    startSize = 0.11f * VisualRange(0.7f, 1.3f),
                    startLifetime = 0.32f * VisualRange(0.7f, 1.15f),
                }, 1);
            }
        }

        private void Play(AbilityFxEvent cue) => Play(cue, null);
        private void Play(AbilityFxEvent cue, Color? tint)
        {
            if (!isActiveAndEnabled || intensity <= 0f || !EnsurePool()) return;
            AbilityFxProfile.Style style = profile.Find(cue.Cue);
            if (style == null) return;
            ReceivedCueCount++;
            LastCue = cue.Cue;
            Color color = tint ?? style.color;
            Burst(style, color, cue.Position, cue.Direction, style.particles);
            if (style.ringRadius > 0f)
            {
                Ring ring = rings[ringCursor++ % rings.Length];
                ring.position = cue.Position;
                ring.color = color;
                ring.radius = style.ringRadius * (ReduceEffects ? 0.55f : 1f);
                ring.lifetime = Mathf.Max(0.15f, style.lifetime);
                ring.age = 0f;
                ring.visual.enabled = true;
                UpdateRing(ring, 0f);
            }
            if (style.flowSeconds > 0f)
            {
                flowStyle = style;
                flowDirection = cue.Direction;
                flowRemaining = style.flowSeconds;
                flowBudget = 0f;
            }
            if (showTrails && !ReduceEffects && style.trailSeconds > 0f)
            {
                Color start = color; start.a = 0.65f * intensity;
                Color end = start; end.a = 0f;
                trail.startColor = start;
                trail.endColor = end;
                trail.emitting = true;
                trailRemaining = style.trailSeconds;
            }
            if (showAfterimages && !ReduceEffects && style.afterimageSeconds > 0f)
            {
                ghostRemaining = style.afterimageSeconds;
                ghostColor = color;
                ghostClock = 0f;
                SpawnGhost();
            }
        }

        private void Burst(AbilityFxProfile.Style style, Color color, Vector2 position, Vector2 direction, int count)
        {
            if (!particles.isPlaying) particles.Play();
            count = Mathf.Clamp(Mathf.RoundToInt(count * intensity * (ReduceEffects ? 0.35f : 1f)), 0, 64);
            for (int i = 0; i < count; i++)
            {
                Vector2 velocity = RandomCircle() * style.speed + direction * (style.speed * style.directionBias);
                var emit = new ParticleSystem.EmitParams
                {
                    position = position + RandomCircle() * 0.22f,
                    velocity = velocity,
                    startColor = color,
                    startSize = style.size * VisualRange(0.6f, 1.3f),
                    startLifetime = style.lifetime * VisualRange(0.7f, 1.15f),
                };
                particles.Emit(emit, 1);
            }
        }

        private float VisualRange(float min, float max) => Mathf.Lerp(min, max, (float)visualRandom.NextDouble());
        private Vector2 RandomCircle()
        {
            float angle = VisualRange(0f, Mathf.PI * 2f), radius = Mathf.Sqrt(VisualRange(0f, 1f));
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        private void LateUpdate()
        {
            if (fxRoot == null || rings[0] == null) return;
            float dt = Time.deltaTime;
            if (flowRemaining > 0f)
            {
                flowRemaining -= dt;
                flowBudget += flowStyle.flowRate * dt;
                int count = Mathf.FloorToInt(flowBudget);
                flowBudget -= count;
                if (count > 0) Burst(flowStyle, flowStyle.color, character.Body.position + flowDirection * 0.35f, flowDirection, count);
            }
            trailRemaining = Mathf.Max(0f, trailRemaining - dt);
            if (trailRemaining == 0f) trail.emitting = false;
            if (ghostRemaining > 0f)
            {
                ghostRemaining -= dt;
                ghostClock += dt;
                if (ghostClock >= 0.055f) { ghostClock %= 0.055f; SpawnGhost(); }
            }
            foreach (Ring ring in rings) if (ring.visual.enabled) UpdateRing(ring, dt);
            foreach (Ghost ghost in ghosts)
            {
                if (!ghost.visual.enabled) continue;
                ghost.age += dt;
                float t = ghost.age / GhostLifetime;
                ghost.visual.enabled = t < 1f;
                ghost.visual.transform.position = ghost.position;
                Color color = ghost.color; color.a = 0.36f * (1f - Mathf.Clamp01(t)) * intensity;
                ghost.visual.color = color;
            }
        }
        private void UpdateRing(Ring ring, float dt)
        {
            ring.age += dt;
            float t = Mathf.Clamp01(ring.age / ring.lifetime);
            ring.visual.enabled = t < 1f;
            ring.visual.transform.position = ring.position;
            float radius = ring.radius * Mathf.Lerp(0.15f, 1f, 1f - Mathf.Pow(1f - t, 3f));
            // Parent may move or scale; pulse centers stay at their original world position.
            Vector3 parentScale = fxRoot.lossyScale;
            ring.visual.transform.localScale = new Vector3(radius / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)), radius / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)), 1f);
            Color color = ring.color; color.a = Mathf.Pow(1f - t, 2f) * intensity * 0.75f;
            ring.visual.startColor = ring.visual.endColor = color;
        }
        private void SpawnGhost()
        {
            if (actorVisual == null || actorVisual.sprite == null) return;
            Ghost ghost = ghosts[ghostCursor++ % ghosts.Length];
            ghost.visual.sprite = actorVisual.sprite;
            ghost.visual.flipX = actorVisual.flipX;
            ghost.visual.flipY = actorVisual.flipY;
            ghost.visual.transform.rotation = actorVisual.transform.rotation;
            Vector3 scale = actorVisual.transform.lossyScale, parent = fxRoot.lossyScale;
            ghost.visual.transform.localScale = new Vector3(scale.x / Mathf.Max(0.001f, Mathf.Abs(parent.x)), scale.y / Mathf.Max(0.001f, Mathf.Abs(parent.y)), 1f);
            ghost.position = actorVisual.transform.position;
            ghost.visual.transform.position = ghost.position;
            ghost.color = ghostColor;
            ghost.age = 0f;
            ghost.visual.enabled = true;
        }
        public void Clear()
        {
            flowRemaining = trailRemaining = ghostRemaining = flowBudget = ghostClock = 0f;
            if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (trail != null) { trail.emitting = false; trail.Clear(); }
            foreach (Ring ring in rings) if (ring != null) ring.visual.enabled = false;
            foreach (Ghost ghost in ghosts) if (ghost != null) ghost.visual.enabled = false;
            if (character != null) { lastGrade = character.Grade; lastWorld = character.WorldGrade; }
        }
    }
}
