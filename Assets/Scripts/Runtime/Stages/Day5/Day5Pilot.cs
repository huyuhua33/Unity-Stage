using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    // Day5 P: replays the web Day 4 easy-version plans (Resources/Autopilot/Day5Plans.json) step by step, in web room
    // coordinates (px from the room's top-left, y down, 64 px per unit, the feet as the position), each room from its start.
    //   walk x [keys] | tap key | when cond [keys] a b | until cond a b n (back n steps) | jump keys s | hold keys s | wait s | fly keys
    [DisallowMultipleComponent, RequireComponent(typeof(Day3Route))]
    public sealed class Day5Pilot : MonoBehaviour
    {
        private const float U = 64f, H = 720f;
        private static Dictionary<string, JObject> plans;
        private Day3Route route;
        private PlatformerMotor motor;
        private PlatformerInput input;
        private CharacterAbilityController actor;
        private Day5Launcher launcher;
        private Collider2D shape;
        private JObject plan;
        private string room;
        private int i, dir, lastWalk = 1;
        private float t, roomT, still, lastX;
        private JArray fly;
        private readonly List<ShuttlePlatform2D> carts = new();
        // Web cart x: its left edge, px from the room's left.
        private float CartX(int k) => k < carts.Count ? (carts[k].transform.position.x - Origin.x) * U - carts[k].GetComponent<BoxCollider2D>().size.x * U * 0.5f : float.NaN;
        public string Status { get; private set; } = "";
        public static bool Trace;
        public static string SampleRoom; public static float SampleFrom, SampleTo; private static int sampleN; // Trace: position every 2 steps in this window
        public static bool Braking { get; private set; }
        private static readonly Queue<string> recent = new();
        public static string Recent => string.Join(" | ", recent);
        public static void Note(string line)
        {
            recent.Enqueue(line); while (recent.Count > 16) recent.Dequeue();
            if (Trace) Debug.Log("[DAY5] " + line);
        }

        private void Awake()
        {
            route = GetComponent<Day3Route>(); motor = GetComponent<PlatformerMotor>(); input = GetComponent<PlatformerInput>();
            actor = GetComponent<CharacterAbilityController>(); launcher = GetComponent<Day5Launcher>(); shape = GetComponent<Collider2D>();
            if (plans == null) Load();
        }
        // In the editor the plan file is re-read on every room start, so a tuned number applies without recompiling.
        private static void Load()
        {
            plans = new Dictionary<string, JObject>();
            string json = null;
#if UNITY_EDITOR
            if (System.IO.File.Exists(EditorPath)) json = System.IO.File.ReadAllText(EditorPath);
#endif
            json ??= Resources.Load<TextAsset>("Autopilot/Day5Plans")?.text;
            if (json != null) foreach (var p in JObject.Parse(json).Properties()) plans[p.Name] = (JObject)p.Value;
        }
        private const string EditorPath = "Assets/Resources/Autopilot/Day5Plans.json";
        private void OnEnable() { motor.Respawned += Restart; LevelProgressController.Hurt += Hurt; }
        private void OnDisable() { motor.Respawned -= Restart; LevelProgressController.Hurt -= Hurt; }
        private void Hurt(CharacterHazardKind kind)
        {
            if (room == null) return;
            string by = "";
            if (Trace) { var st = new System.Diagnostics.StackTrace(2, false); for (int f = 0; f < Mathf.Min(3, st.FrameCount); f++) by += " < " + st.GetFrame(f).GetMethod()?.DeclaringType?.Name + "." + st.GetFrame(f).GetMethod()?.Name; }
            Note($"{room} HURT {kind}{by}");
        }
        private void Restart()
        {
            if (room != null)
            {
                string by = "";
                if (Trace) { var st = new System.Diagnostics.StackTrace(2, false); for (int f = 0; f < Mathf.Min(4, st.FrameCount); f++) by += " < " + st.GetFrame(f).GetMethod()?.DeclaringType?.Name + "." + st.GetFrame(f).GetMethod()?.Name; }
                deaths++; Note($"{room} DIED at step{i} t{roomT:F2} x{X:F0} y{Y:F0}{by}");
            }
            restarting = room; room = null;
        }
        private int deaths; private string restarting;
        public static string Summary = "";

        // Called by Autopilot every physics step while P is on.
        public void Drive(float dt)
        {
            if (route.CurrentRoom != room)
            {
                if (room != null && route.CurrentRoom != room) { Summary += $" {room}:ok({roomT:F1}s,{deaths}x)"; deaths = 0; Debug.Log("[DAY5] " + Summary); }
                room = route.CurrentRoom; i = 0; t = 0f; roomT = 0f; fly = null; lastWalk = 1;
                if (Application.isEditor) Load();
                carts.Clear();
                if (route.CurrentRoomSpawn != null)
                {
                    carts.AddRange(route.CurrentRoomSpawn.parent.GetComponentsInChildren<ShuttlePlatform2D>());
                    carts.Sort((a, b) => a.transform.position.y != b.transform.position.y ? b.transform.position.y.CompareTo(a.transform.position.y) : a.transform.position.x.CompareTo(b.transform.position.x));
                }
                plan = room != null && plans.TryGetValue(room, out var p) ? p : null;
                Status = plan == null ? $"{room}: no plan" : $"{room}: plan";
            }
            roomT += dt;
            if (Trace && room == SampleRoom && roomT >= SampleFrom && roomT <= SampleTo && (sampleN++ & 1) == 0)
            {
                var hits = new List<ContactPoint2D>(); var cf = new ContactFilter2D(); cf.SetLayerMask(1); cf.useTriggers = false; shape.attachedRigidbody.GetContacts(cf, hits);
                string on = string.Join(",", hits.Select(c => $"{c.collider.name}/{c.normal.y:F1}/d{(shape.bounds.min.y - c.collider.bounds.max.y) * U:F1}/e{c.collider.usedByEffector}/L{c.collider.gameObject.layer}/v{(c.collider.GetComponent<IPlatformSurface>()?.Velocity.x ?? 0f) * U:F0}").Distinct());
                Debug.Log($"[POS] {roomT:F2} x{X:F0} y{Y:F0} vx{motor.Velocity.x * U:F0} vy{Vy:F0} g{(motor.IsGrounded ? 1 : 0)} i{i}{(launcher != null && launcher.Launched ? " L" : "")}{(launcher != null && launcher.Stopped ? " S" : "")} en{(motor.isActiveAndEnabled ? 1 : 0)} mc{(motor.HasMotionControl ? 1 : 0)} {on} bins {string.Join(" ", Day5Bin.All.Where(b => b.RoomId == room && b.Alive).Select(b => $"{(b.Monster ? "m" : "b")}{b.WebX:F0},{H - (b.Bounds.yMin - Origin.y) * U:F0}"))}");
            }
            var keys = new HashSet<string>();
            bool jumpPress = false;
            JArray steps = plan?["steps"] as JArray;
            if (steps != null && i < steps.Count)
            {
                var s = (JArray)steps[i];
                string kind = (string)s[0];
                bool first = t == 0f; t += dt;
                bool done = false;
                switch (kind)
                {
                    case "wait": done = t >= (float)s[1]; break;
                    case "tap": Tap((string)s[1], ref jumpPress); done = true; break;
                    case "walk":
                        float x = X, target = (float)s[1];
                        if (first) { dir = target > x ? 1 : -1; lastX = x; still = 0f; }
                        still = Mathf.Abs(x - lastX) < 0.5f ? still + dt : 0f; lastX = x;
                        // Unity lands a few px off the web build: a target just behind him is reached, not walked back to.
                        bool skip = first && i > 0 && dir < 0 && x - target < 40f && lastWalk > 0;
                        done = (dir > 0 ? x >= target : x <= target) || still > 0.4f || skip;
                        if (done && !skip) lastWalk = dir;
                        if (!done) { keys.Add(dir > 0 ? "KeyD" : "KeyA"); Add(keys, s.Count > 2 ? s[2] as JArray : null); }
                        break;
                    case "when": Add(keys, s.Count > 2 ? s[2] as JArray : null); done = Cond((string)s[1], s.Count > 3 ? s[3] : null, s.Count > 4 ? s[4] : null); break;
                    case "fly": fly = s[1] as JArray; done = true; break;
                    case "until":
                        if (!Cond((string)s[1], s.Count > 2 ? s[2] : null, s.Count > 3 ? s[3] : null)) { i -= (int)s[4]; t = 0f; Feed(keys, false); return; }
                        done = true; break;
                    case "jump": case "hold":
                        if (first && kind == "jump") jumpPress = true;
                        if (kind == "jump") keys.Add("Space");
                        Add(keys, s[1] as JArray); done = t >= (float)s[2]; break;
                    default: done = true; break;
                }
                if (done)
                {
                    Note($"{room} {i}:{s.ToString(Newtonsoft.Json.Formatting.None)} t{roomT:F2} x{X:F0} y{Y:F0} vy{Vy:F0} g{(motor.IsGrounded ? 1 : 0)} gr{actor.Grade} w{actor.WorldGrade}{(Launched ? " L" : "")}");
                    i++; t = 0f;
                }
            }
            if (launcher != null && (launcher.Launched || launcher.Stopped)) { keys.Clear(); Add(keys, fly ?? plan?["fly"] as JArray); }
            Feed(keys, jumpPress);
        }

        private void Feed(HashSet<string> keys, bool jumpPress)
        {
            Vector2 d = new((keys.Contains("KeyD") ? 1 : 0) - (keys.Contains("KeyA") ? 1 : 0), (keys.Contains("KeyW") ? 1 : 0) - (keys.Contains("KeyS") ? 1 : 0));
            // The web build stops dead when no direction is held; Unity's runner keeps sliding, so the pilot brakes for it
            // (never on a belt, cart or wine spill, where the web build is carried along too).
            float vx = motor.Velocity.x - (motor.IsGrounded ? motor.Carry : 0f);
            Braking = d.x == 0f && !Launched && Mathf.Abs(vx) > 0.4f && !(motor.IsGrounded && (Mathf.Abs(motor.Carry) > 0.01f || OnSlick()));
            if (Braking) d.x = -Mathf.Sign(vx);
            input.Feed(d, keys.Contains("Space"));
            if (jumpPress) input.Press("Jump");
        }
        private void Tap(string key, ref bool jumpPress)
        {
            if (key == "KeyJ") input.Press("Shadow");
            else if (key == "KeyK") input.Press("Sober");
            else if (key == "Space" || key == "KeyW") jumpPress = true;
        }
        private readonly Collider2D[] under = new Collider2D[4];
        private bool OnSlick()
        {
            Bounds b = shape.bounds;
            int n = Physics2D.OverlapBoxNonAlloc(new Vector2(b.center.x, b.min.y - 0.03f), new Vector2(b.size.x, 0.05f), 0f, under);
            for (int k = 0; k < n; k++) if (under[k].GetComponent<SlickSurface2D>() != null) return true;
            return false;
        }
        private static void Add(HashSet<string> keys, JArray list) { if (list != null) foreach (var k in list) keys.Add((string)k); }

        // Web order: a room's own trains, then its stretch of the line (Day5Train.Order); bins row by row, left to right.
        private Day5Train Train(int k)
        {
            Day5Train found = null;
            foreach (var t in Day5Train.All) if (t.RoomId == room && t.Order == k) found = t;
            return found;
        }
        private Day5Bin Bin(int k)
        {
            var list = new List<Day5Bin>();
            foreach (var b in Day5Bin.All) if (b.RoomId == room) list.Add(b);
            list.Sort((a, c) => Mathf.Abs(a.Home.y - c.Home.y) > 0.01f ? c.Home.y.CompareTo(a.Home.y) : a.Home.x.CompareTo(c.Home.x));
            return k < list.Count ? list[k] : null;
        }
        private bool Held()
        {
            if (route.CurrentRoomSpawn == null) return false;
            var circuit = route.CurrentRoomSpawn.parent.GetComponent<Day3Circuit>();
            return circuit != null && circuit.Sensed;
        }
        private Vector2 Origin => route.CurrentRoomSpawn != null ? (Vector2)route.CurrentRoomSpawn.parent.position : Vector2.zero;
        private float X => (motor.Position.x - Origin.x) * U;
        private float Y => H - (shape.bounds.min.y - Origin.y) * U;
        private float Vy => -motor.Velocity.y * U;
        private bool Launched => launcher != null && (launcher.Launched || launcher.Stopped);
        private static float B(JToken b) => b != null && b.Type is JTokenType.Float or JTokenType.Integer ? (float)b : 0f;
        private bool Cond(string name, JToken a, JToken b = null)
        {
            float v = a != null && a.Type is JTokenType.Float or JTokenType.Integer ? (float)a : 0f;
            switch (name)
            {
                case "apex": return !motor.IsGrounded && Vy >= 0f;
                case "rising": return Vy < -100f;
                case "ground": return motor.IsGrounded;
                case "air": return !motor.IsGrounded;
                case "grade0": return actor.Grade == 0;
                case "grade1": return actor.Grade == 1;
                case "grade2": return actor.Grade == 2;
                case "world0": return actor.WorldGrade == 0;
                case "world1": return actor.WorldGrade > 0;
                case "launched": return launcher != null && launcher.Launched; // the web build counts the flight, not the freeze before it
                case "landed": return !Launched && motor.IsGrounded;
                case "xgt": return X > v;
                case "xlt": return X < v;
                case "ygt": return Y > v;
                case "ylt": return Y < v;
                case "vygt": return Vy > v;
                case "tgt": return roomT > v;
                case "cartxgt": return CartX((int)v) > B(b);
                case "cartxlt": return CartX((int)v) < B(b);
                case "held": return Held();
                case "trainin": return Train((int)v) is Day5Train ti && ti.Passing;
                case "trainout": return !(Train((int)v) is Day5Train to && to.Passing);
                case "trainxgt": return Train((int)v) is Day5Train tg && tg.Passing && tg.PassX > B(b);
                case "trainxlt": return Train((int)v) is Day5Train tl && tl.Passing && tl.PassX < B(b);
                case "nextlt": return Train((int)v) is Day5Train tn && !tn.Passing && tn.NextIn < B(b);
                case "monxgt": return Bin((int)v) is Day5Bin mg && mg.WebX > B(b);
                case "monxlt": return Bin((int)v) is Day5Bin ml && ml.WebX < B(b);
                default: Status = $"{room}: unsupported '{name}'"; return true; // trains, bins, carts, sensors: not in Unity yet
            }
        }
    }
}
