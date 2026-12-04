using System.Collections.Generic;
using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    // Web Day 4 bin (B). Sober it is a one-tile box you can stand on. Drunk it grows legs and patrols (150 px/s), turning at
    // walls, ledges and bodies; touching it kills. A flight or a train throws it away for good (until the room resets).
    // When the world sobers up it turns back into a box on the cell it stands on. Alive bins hold sensors.
    // The position is the feet (bottom centre), the same as the web build.
    [DisallowMultipleComponent, DefaultExecutionOrder(-30), RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class Day5Bin : MonoBehaviour
    {
        private const float U = 64f, T = 40f / 64f, HalfW = 18f / 64f, Tall = 40f / 64f, Speed = 150f / 64f, Gravity = 31.25f, MaxFall = 900f / 64f;
        [SerializeField] private Day3Room room;
        [SerializeField] private int startDirection = -1;
        [SerializeField] private Transform visual;
        [SerializeField] private GameObject legs;
        [SerializeField, Tooltip("Imported bin picture: the sober box, or the drunk walk loop.")] private SpriteRenderer art;
        [SerializeField] private Sprite sober;
        [SerializeField] private Sprite[] drunk = System.Array.Empty<Sprite>();
        [SerializeField] private float framesPerSecond = 11f;

        private static readonly List<Day5Bin> all = new();
        public static IReadOnlyList<Day5Bin> All => all;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => all.Clear();

        private Rigidbody2D rb;
        private BoxCollider2D box;
        private LevelWorldState world;
        private LevelProgressController progress;
        private Collider2D runner;
        private Vector2 home, position, fly;
        private int direction;
        private float fall, hop;
        private bool monster, flying;
        private readonly Collider2D[] hits = new Collider2D[8];
        private ContactFilter2D solids;

        public bool Alive { get; private set; } = true;
        public bool Monster => Alive && monster;
        public string RoomId => room != null ? room.id : "";
        public Vector2 Home => home;
        public float WebX => (position.x - room.transform.position.x) * U;
        public Rect Bounds => Rect.MinMaxRect(position.x - HalfW, position.y, position.x + HalfW, position.y + Tall);

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
            box = GetComponent<BoxCollider2D>();
            home = position = rb.position; direction = startDirection;
            solids.useTriggers = false;
            world = GetComponentInParent<LevelWorldState>(true);
            SetMonster(false);
        }
        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        public void ResetBin()
        {
            position = home; rb.position = home; transform.position = home; direction = startDirection; fall = 0f; flying = false;
            Alive = true; box.enabled = true; if (visual != null) { visual.gameObject.SetActive(true); visual.localRotation = Quaternion.identity; }
            SetMonster(false);
        }

        public void Knock(float vx, float vy)
        {
            if (!Alive) return;
            Alive = false; flying = true; box.enabled = false; GameSfx.Play("bounce"); GameFeel.Rumble(0.4f, 0.4f, 0.1f);
            fly = new Vector2(vx / U, -vy / U);
            SetMonster(true);
        }

        private HazardOutline outline;
        // Only the drunk bin monster bites, so only it is outlined.
        private void Start() { if (art != null) outline = HazardOutline.Attach(this, null, followHitbox: false, visual: art, pulse: true); }

        private void Update()
        {
            if (outline != null) outline.enabled = Monster;
            if (art == null) return;
            if (monster && drunk.Length > 0) { art.sprite = drunk[(int)(Time.time * framesPerSecond) % drunk.Length]; }
            else if (sober != null) art.sprite = sober;
        }

        private bool Drunk
        {
            get
            {
                if (world == null) world = FindAnyObjectByType<LevelWorldState>();
                return world != null && world.Character != null && world.Character.WorldGrade > 0;
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (!Alive)
            {
                if (!flying) return;
                fly.y = Mathf.Max(fly.y - Gravity * dt, -MaxFall * 2f);
                position += fly * dt;
                if (visual != null) visual.Rotate(0f, 0f, -12f * Mathf.Rad2Deg * dt);
                if (position.y < room.transform.position.y - 3f) { flying = false; if (visual != null) visual.gameObject.SetActive(false); }
                rb.MovePosition(position); return;
            }
            bool drunk = Drunk;
            if (drunk && !monster) { SetMonster(true); hop = 0f; }
            else if (!drunk && monster) TrySettle();
            if (monster) Walk(dt);
            rb.MovePosition(position);
            Bite();
        }

        // Web: back to a bin on its own cell, if that cell is free, stands on something and is not where Jimmy is.
        private void TrySettle()
        {
            Vector2 o = room.transform.position;
            float cx = Mathf.Floor((position.x - o.x) / T) * T + T * 0.5f + o.x;
            float cy = Mathf.Floor((position.y - o.y + 0.01f) / T) * T + o.y;
            if (!Solid(new Vector2(cx, cy - T * 0.5f)) || Solid(new Vector2(cx, cy + T * 0.5f))) return;
            if (FindRunner() && runner.bounds.Intersects(new Bounds(new Vector2(cx, cy + T * 0.5f), new Vector2(T, T)))) return;
            position = new Vector2(cx, cy); fall = 0f;
            SetMonster(false);
        }

        private void Walk(float dt)
        {
            hop += dt;
            if (visual != null) visual.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(hop * 9f)) * 0.08f, 0f);
            bool under = Solid(new Vector2(position.x, position.y - 0.03f));
            if (!under)
            {
                fall = Mathf.Max(fall - Gravity * dt, -MaxFall);
                position.y += fall * dt;
                Vector2 o = room.transform.position;
                if (Solid(new Vector2(position.x, position.y + 0.005f))) { position.y = Mathf.Ceil((position.y - o.y) / T) * T + o.y; fall = 0f; }
                if (position.y < o.y - 1.5f) { Alive = false; box.enabled = false; if (visual != null) visual.gameObject.SetActive(false); }
                return;
            }
            fall = 0f;
            float ahead = position.x + direction * (HalfW + 2f / U);
            bool wall = Solid(new Vector2(ahead, position.y + T * 0.5f));
            bool edge = !Solid(new Vector2(ahead, position.y - T * 0.5f));
            if (wall || edge || BodyAhead()) direction = -direction;
            else position.x += direction * Speed * dt;
        }

        // Web: a body 84 px wide on the bin's level, in front of it.
        private bool BodyAhead()
        {
            foreach (var plank in Day3BodyPlank.Active)
            {
                if (plank == null) continue;
                Vector2 b = plank.transform.position;
                if (Mathf.Abs(b.y - position.y) < 30f / U && (b.x - position.x) * direction > 0f && Mathf.Abs(b.x - position.x) < (42f + 18f + 4f) / U) return true;
            }
            return false;
        }

        private void Bite()
        {
            if (!Monster || !FindRunner()) return;
            Bounds p = runner.bounds; const float i = 4f / U;
            if (progress.HurtArea.Overlaps(Bounds) && Rect.MinMaxRect(p.min.x + i, p.min.y, p.max.x - i, p.max.y - i).Overlaps(Bounds)) progress.ReceiveHazard(CharacterHazardKind.Bin);
        }

        private bool Solid(Vector2 point)
        {
            int n = Physics2D.OverlapPoint(point, solids, hits);
            for (int k = 0; k < n; k++)
            {
                var c = hits[k];
                if (c == box || c.usedByEffector || c.isTrigger) continue;
                if (c.attachedRigidbody != null && c.attachedRigidbody.GetComponent<PlatformerMotor>() != null) continue;
                if (c.GetComponentInParent<Day5Train>() != null) continue;
                return true;
            }
            return false;
        }

        private bool FindRunner()
        {
            if (runner != null) return true;
            progress = FindAnyObjectByType<LevelProgressController>();
            runner = progress != null ? progress.GetComponent<Collider2D>() : null;
            return runner != null;
        }

        private void SetMonster(bool on)
        {
            monster = on;
            box.isTrigger = on;
            box.size = on ? new Vector2(HalfW * 2f, Tall) : new Vector2(T, T);
            box.offset = new Vector2(0f, (on ? Tall : T) * 0.5f);
            if (legs != null) legs.SetActive(on && Alive);
            if (!on && visual != null) visual.localPosition = Vector3.zero;
        }
    }
}
