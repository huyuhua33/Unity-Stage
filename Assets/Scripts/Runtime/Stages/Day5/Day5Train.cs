using System.Collections.Generic;
using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    // Web Day 4 train (METRO line and room.trains), in web px: x from the room's left, the rail row's top edge is the
    // train's bottom, 120 px tall. A line train keeps a day-wide clock (shifted per room so one train runs down the line);
    // an extra train keeps the room's own clock. Each departure picks its direction from the world at that moment
    // (drunkDir). Touching the hull kills, in flight too; the roof (when it has one) is a platform that carries you.
    // Only the room the runner is in runs its trains, clipped to the room, so neighbours laid side by side never see them.
    [DisallowMultipleComponent, DefaultExecutionOrder(-40), RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class Day5Train : MonoBehaviour, IPlatformSurface
    {
        public const float U = 64f, W = 1280f, H = 720f, Tall = 120f, Warn = 1.2f, Tile = 40f;
        [SerializeField] private Day3Room room;
        [SerializeField] private float rail = 17f, length = 1100f, speed = 900f, period = 4.5f, offset;
        [SerializeField] private int direction = 1, drunkDirection;
        [SerializeField] private bool roof = true, global = true;
        [SerializeField] private SpriteRenderer body, stripe, lamp, band;
        [SerializeField, Tooltip("Imported train picture (逐格 frames, padding around the body); replaces body and stripe.")] private SpriteRenderer art;
        [SerializeField] private Sprite[] frames = System.Array.Empty<Sprite>();
        [SerializeField] private float framesPerSecond = 10.5f;
        [SerializeField, Tooltip("Room-sized mask: the picture only shows inside the room it runs in.")] private SpriteMask mask;
        [SerializeField, Tooltip("Index in the web room's train list (room.trains first, then the line).")] private int order;

        private static double dayStart = -1; private static string dayScene;
        private static readonly List<Day5Train> all = new();
        public static IReadOnlyList<Day5Train> All => all;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { all.Clear(); dayStart = -1; dayScene = null; }

        private Rigidbody2D rb;
        private BoxCollider2D top;
        private LevelWorldState world;
        private Day3Route route;
        private LevelProgressController progress;
        private Collider2D runner;
        private double roomStart;
        private int lastN = int.MinValue, passDir;
        private bool wasCurrent;

        public string RoomId => room != null ? room.id : "";
        public bool Passing { get; private set; }
        public float PassX { get; private set; } // web px, the train's left end
        public int Order => order;
        public Vector2 Velocity => Passing ? new Vector2(passDir * speed / U, 0f) : Vector2.zero;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            top = GetComponent<BoxCollider2D>(); top.usedByEffector = roof; top.enabled = false;
            world = GetComponentInParent<LevelWorldState>(true);
        }
        private void OnEnable() { all.Add(this); lastN = int.MinValue; Hide(); }
        private void OnDisable() { all.Remove(this); Hide(); }

        private static double DayTime(string scene)
        {
            if (dayStart < 0 || dayScene != scene || Time.fixedTimeAsDouble < dayStart) { dayStart = Time.fixedTimeAsDouble; dayScene = scene; }
            return Time.fixedTimeAsDouble - dayStart;
        }
        private double Clock => (global ? DayTime(gameObject.scene.path) : Time.fixedTimeAsDouble - roomStart) + offset;
        private bool Drunk => world != null && world.Character != null && world.Character.WorldGrade > 0;
        private int DepartDir => Drunk && drunkDirection != 0 ? drunkDirection : direction;
        /// Seconds until the next departure (web nextTrain).
        public float NextIn => (float)(period - ((Clock % period) + period) % period);

        public void ResetTrain() { roomStart = Time.fixedTimeAsDouble; lastN = int.MinValue; }

        private void FixedUpdate()
        {
            if (!Find()) return;
            bool current = route.CurrentRoom == RoomId;
            if (current && !wasCurrent) ResetTrain();
            wasCurrent = current;
            if (mask != null) mask.enabled = current;
            if (!current) { Passing = false; Hide(); return; }

            double clock = Clock; int n = (int)System.Math.Floor(clock / period);
            float dt = Time.fixedDeltaTime;
            if (lastN == int.MinValue)
            {
                // Entering mid-cycle: a train already under way stays under way (web loadRoom).
                lastN = n; passDir = DepartDir;
                float travelled = (float)(clock - n * period) * speed;
                Passing = travelled < W + length;
                PassX = passDir > 0 ? -length + travelled : W - travelled;
            }
            else if (n != lastN)
            {
                lastN = n; passDir = DepartDir; Passing = true; PassX = passDir > 0 ? -length : W;
                GameFeel.Shake(0.06f, 0.3f); GameSfx.Play("train.pass");
            }
            else if (Passing)
            {
                PassX += passDir * speed * dt;
                if (PassX > W + 10f || PassX + length < -10f) Passing = false;
            }
            if (!Passing) { Hide(); return; }
            Place();
            Strike();
        }

        // The visible part inside the room; the collider and the picture follow it.
        private void Place()
        {
            float l = Mathf.Max(PassX, 0f), r = Mathf.Min(PassX + length, W);
            Vector2 origin = room.transform.position;
            if (r - l < 1f) { Hide(); return; }
            float bottom = rail * Tile;
            Vector2 center = origin + new Vector2((l + r) * 0.5f / U, (H - bottom + Tall * 0.5f) / U);
            Vector2 size = new((r - l) / U, Tall / U);
            // The roof is the whole train, moved, never resized: a resized collider drops its contacts every step, so the
            // runner on it would never count as standing (nor be carried). Only the room he is in runs, so the part
            // beyond its edges touches nothing.
            rb.MovePosition(new Vector2(origin.x + (PassX + length * 0.5f) / U, center.y));
            top.enabled = roof;
            var roofSize = new Vector2(length / U, 0.12f);
            if (top.size != roofSize) { top.size = roofSize; top.offset = new Vector2(0f, size.y * 0.5f - 0.06f); }
            if (art != null)
            {
                // The whole picture rides the train; the mask cuts it at the room's edges.
                art.enabled = true; art.flipX = passDir < 0;
                art.transform.position = new Vector3(origin.x + (PassX + length * 0.5f) / U, center.y, art.transform.position.z);
                if (frames.Length > 0) art.sprite = frames[(int)(Time.time * framesPerSecond) % frames.Length];
                return;
            }
            if (body != null) { body.enabled = true; body.transform.localScale = new Vector3(size.x, size.y, 1f); }
            if (stripe != null) { stripe.enabled = true; stripe.transform.localScale = new Vector3(size.x, 0.19f, 1f); }
        }

        // Web: the runner dies on overlap unless he rides this train (his box inset 4 px, 2 px at the feet);
        // guards and bin monsters in the way are thrown.
        private void Strike()
        {
            Rect box = Box();
            if (runner != null && progress != null)
            {
                Bounds p = runner.bounds; const float i = 4f / U, f = 2f / U;
                Rect pr = Rect.MinMaxRect(p.min.x + i, p.min.y + f, p.max.x - i, p.max.y - i);
                bool riding = roof && p.min.y >= box.yMax - 0.06f;
                if (!riding && pr.Overlaps(box) && progress.HurtArea.Overlaps(box)) progress.ReceiveHazard(CharacterHazardKind.Train);
            }
            foreach (var bin in Day5Bin.All)
                if (bin.RoomId == RoomId && bin.Alive && bin.Bounds.Overlaps(box)) bin.Knock(passDir * 800f, -600f);
            foreach (var patrol in room.GetComponentsInChildren<Day3Patrol>())
            {
                var c = patrol.GetComponent<Collider2D>();
                if (c != null && Rect.MinMaxRect(c.bounds.min.x, c.bounds.min.y, c.bounds.max.x, c.bounds.max.y).Overlaps(box)) patrol.gameObject.SetActive(false);
            }
        }
        private Rect Box()
        {
            Vector2 o = room.transform.position;
            float l = Mathf.Max(PassX, 0f), r = Mathf.Min(PassX + length, W), b = rail * Tile;
            return Rect.MinMaxRect(o.x + l / U, o.y + (H - b) / U, o.x + r / U, o.y + (H - b + Tall) / U);
        }

        private bool warned;
        private void Update()
        {
            if (lamp == null || band == null) return;
            bool warning = wasCurrent && !Passing && NextIn < Warn;
            if (warning && !warned) GameSfx.Play("train.warn");
            warned = warning;
            bool show = warning && Mathf.FloorToInt(Time.time * 8f) % 2 == 0;
            lamp.enabled = band.enabled = show;
            if (!show) return;
            int dir = DepartDir; float b = rail * Tile;
            lamp.transform.localPosition = new Vector3((dir > 0 ? 18f : W - 18f) / U, (H - b + Tall * 0.5f) / U, 0f);
        }

        private void Hide()
        {
            if (top != null) top.enabled = false;
            if (body != null) body.enabled = false;
            if (stripe != null) stripe.enabled = false;
            if (art != null) art.enabled = false;
        }

        private bool Find()
        {
            if (route != null && runner != null) return true;
            progress = FindAnyObjectByType<LevelProgressController>();
            if (progress == null) return false;
            route = progress.GetComponent<Day3Route>(); runner = progress.GetComponent<Collider2D>();
            if (world == null) world = FindAnyObjectByType<LevelWorldState>();
            return route != null;
        }
    }
}
