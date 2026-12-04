using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    // P: auto-clear, as in the web build. Each checkpoint (Day3: each room spawn) has a short route script in
    // Resources/Autopilot/<Scene>.txt; the autopilot presses the same inputs a player would and reacts to where
    // the body really is, so a route survives small physics differences. Positions are relative to the checkpoint.
    //
    //   [Room L3-1/Spawn]          section = checkpoint parent name / checkpoint name (or just its name)
    //   go 4.5                     walk to x and stop          run 9      hold toward x until passed (keeps holding)
    //   left | right | stop        hold a direction            jump [s]   press jump, hold it s seconds (0.45)
    //   fart | drink | press A     press K, E or action A      wait s     land       until x>3 (x y vx vy, < or >)
    //   peak                       until vy<0                  log text   end
    //   shutter X [s]              wait for the shutter at relative X to retract with at least s seconds left open
    //   world                      use world coordinates for this section
    //   walk X                     steer to X and wait for ground support
    //   aim X                      steer toward X during subsequent waits
    //   leap X [boosts]            ground jump to X, using the given number of K boosts near the apex
    //   climb X Feet [boosts]      leap only when starting below the given foot height
    //   select Name                select a scene object (Name or Parent/Name) for ox, ovx and powered queries
    //   follow Lead [MinX]         steer toward the selected object's X plus Lead, clamped to MinX if supplied
    [DefaultExecutionOrder(-200)]
    public sealed class Autopilot : MonoBehaviour
    {
        public static Autopilot Instance { get; private set; }
        public static event Action<string> Report;
        public bool Active { get; private set; }
        public string Status { get; private set; } = "";

        private const float StepTimeout = 20f;
        private struct Op { public string name; public string[] args; public int line; }

        private InputAction toggle;
        private readonly Dictionary<string, List<Op>> routes = new(StringComparer.Ordinal);
        private string routeScene;
        private LevelProgressController progress;
        private PlatformerMotor motor;
        private PlatformerInput input;
        private CharacterAbilityController character;
        private Collider2D shape;
        private FirstDrinkTutorial firstDrink;
        private Day3Route day3;
        private Day3Circuit circuit;
        private List<Op> ops;
        private NarrativePlayer[] narratives = Array.Empty<NarrativePlayer>();
        private ShuttlePlatform2D[] carts = Array.Empty<ShuttlePlatform2D>();
        private string key, pendingKey;
        private Vector2 origin;
        private bool checkpointRoute;
        private Transform selected;
        private IPlatformSurface selectedSurface;
        private Collider2D selectedHitbox;
        private float? aimX;
        private float followLead, followMinimum;
        private bool following, leapStarted;
        private float lastBoost;
        private int boostsLeft;
        private int index;
        private float opTime, move, jumpHold, talkTimer;
        private bool opStarted, finished, holdingJump;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Instance != null) return;
            var go = new GameObject("Autopilot");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<Autopilot>();
        }

        public void SetActive(bool value)
        {
            if (Active == value) return;
            Active = value;
            if (value) LeaderboardRun.Invalidate();
            if (input != null) input.SetOverride(value);
            key = pendingKey = deathKey = null;
            ops = null;
            respawnPending = false;
            deaths = 0;
            talkTimer = 0f;
            Log(value ? "on" : "off");
        }

        private void OnEnable()
        {
            toggle = KeyboardBindings.Action("Game/Autopilot");
            if (toggle != null) toggle.performed += Toggle;
        }

        private void OnDisable()
        {
            if (toggle != null) toggle.performed -= Toggle;
        }

        private void Toggle(InputAction.CallbackContext context)
        {
            if (context.control.device is Keyboard keyboard && context.control == keyboard.pKey && ExhibitionTimer.CanHandOff)
                return;
            if (!SimpleGameMenu.BlocksGameplayInput) SetActive(!Active);
        }

        private void FixedUpdate()
        {
            if (!Active || SimpleGameMenu.BlocksGameplayInput) return;
            if (!Bind()) return;
            if (progress.IsCompleted)
            {
                if (key != "#done") Log($"COMPLETE {SceneManager.GetActiveScene().name}");
                key = "#done"; ops = null; input.Feed(0f, false); return;
            }
            // Day5 replays the web build's own plans instead of a route script.
            // A story-room talk pages itself and holds the plan (a frozen walk would otherwise count as stuck and end early).
            if (progress.TryGetComponent<Day5Pilot>(out var webPlan)) { if (AdvanceDialogue()) input.Feed(0f, false); else webPlan.Drive(Time.fixedDeltaTime); return; }
            bool talking = AdvanceDialogue();
            if (firstDrink != null && firstDrink.WaitingForPress) firstDrink.ConfirmSkill();

            if (respawnPending) JudgeRespawn();
            if (!Active) return;
            if (!input.isActiveAndEnabled || (talking && motor.HasMotionControl))
            {
                input.Feed(0f, false);
                return;
            }
            if (key == null && day3 != null && progress.IsDebugFlightActive)
                day3.SelectFlightRoomForAutopilot();
            Transform cp = RouteSpawn;
            if (cp == null) return;
            string cpKey = KeyOf(cp);
            if (finished && ops != null && cpKey == key && (idle += Time.fixedDeltaTime) > 3f)
            {
                Log($"STUCK [{key}]: route ended without leaving at {Rel(motor.Position)}");
                SetActive(false); return;
            }
            if (cpKey != key && cpKey != pendingKey) pendingKey = cpKey;
            if (pendingKey != null && (day3 != null || ops == null || finished ||
                (!checkpointRoute && Vector2.Distance(motor.Position, cp.position) < 0.3f)))
                Begin(pendingKey, cp, checkpointRoute && ops != null && finished);
            if (ops == null || !motor.isActiveAndEnabled) { input.Feed(0f, false); return; }

            lastPosition = motor.Position;
            // the physics clock since the route began: the first step is frame 0 of the recording
            segmentTime = (float)(Time.fixedTimeAsDouble - segmentStart);
            Step(Time.fixedDeltaTime);
            if (following && selected != null) SteerTo(Mathf.Max(followMinimum, Rel(selected.position).x + followLead));
            else if (aimX.HasValue) SteerTo(aimX.Value);
            input.Feed(move, holdingJump || jumpHold > 0f);
            jumpHold -= Time.fixedDeltaTime;
            if (Trace && (traceTimer -= Time.fixedDeltaTime) <= 0f)
            {
                traceTimer = TraceInterval;
                Vector2 p = Rel(motor.Position), v = motor.Velocity;
                string cartText = "";
                foreach (var cart in carts)
                {
                    if (cart == null || !cart.isActiveAndEnabled) continue;
                    Vector2 c = Rel(cart.transform.position);
                    if (Mathf.Abs(c.x) < 25f && Mathf.Abs(c.y) < 14f) cartText += $" cart({c.x:F2},{c.y:F2},{cart.Velocity.x:F1})";
                }
                foreach (var guard in FindObjectsByType<Day3Patrol>(FindObjectsSortMode.None))
                {
                    Vector2 c = Rel(guard.transform.position);
                    if (Mathf.Abs(c.x) < 25f && Mathf.Abs(c.y) < 14f) cartText += $" guard({c.x:F2},{c.y:F2})";
                }
                Debug.Log($"[AUTO] trace op{index + 1} t{segmentTime:F3} ft{Time.fixedTime:F3} ({p.x:F2},{p.y:F2}) v({v.x:F1},{v.y:F1}) g{(motor.IsGrounded ? 1 : 0)} c{motor.Carry:F1} grade{(character != null ? character.Grade : 0)}{cartText}");
            }
        }

        private bool Bind()
        {
            if (progress != null && progress.isActiveAndEnabled) return true;
            progress = FindAnyObjectByType<LevelProgressController>();
            if (progress == null) return false;
            motor = progress.GetComponent<PlatformerMotor>();
            input = progress.GetComponent<PlatformerInput>();
            character = progress.GetComponent<CharacterAbilityController>();
            shape = progress.GetComponent<Collider2D>();
            day3 = progress.GetComponent<Day3Route>();
            firstDrink = FindAnyObjectByType<FirstDrinkTutorial>();
            input.SetOverride(true);
            motor.Respawned += OnRespawned;
            narratives = FindObjectsByType<NarrativePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            carts = FindObjectsByType<ShuttlePlatform2D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            key = pendingKey = null; ops = null;
            respawnPending = false;
            LoadRoutes();
            checkpointRoute = routeScene == "Day1" || routeScene == "Day2";
            talkTimer = 0f;
            return true;
        }

        private int deaths;
        private string deathKey;
        // Verification aid: log the body every 0.1 s while a route runs.
        public static bool Trace;
        public static float TraceInterval = 0.1f;
        private float traceTimer, segmentTime, idle;
        private double segmentStart;

        // A respawn is either a death or a room entry (Day3 moves the body to the next room's spawn).
        // Decide on the next step, once the checkpoint has had the chance to change.
        private bool respawnPending;
        private void OnRespawned()
        {
            if (Active && key != null && !progress.IsCompleted) respawnPending = true;
        }

        private void JudgeRespawn()
        {
            respawnPending = false;
            string checkpointKey = KeyOf(RouteSpawn);
            if (!checkpointRoute && checkpointKey != key) return;
            Vector2 at = Rel(lastPosition);
            Op op = ops != null && index < ops.Count ? ops[index] : default;
            Log($"DEATH in [{key}] op {index + 1} (line {op.line} {op.name} {string.Join(" ", op.args ?? Array.Empty<string>())}) near ({at.x:F2},{at.y:F2})");
            deaths = deathKey == checkpointKey ? deaths + 1 : 1; deathKey = checkpointKey;
            if (deaths >= 3) { Log($"STUCK [{checkpointKey}]: died 3 times"); SetActive(false); return; }
            pendingKey = checkpointKey; key = null; ops = null;
        }
        private Vector2 lastPosition;

        private Transform RouteSpawn => day3 != null ? day3.CurrentRoomSpawn : progress.Checkpoint;

        private static string KeyOf(Transform t) => t.parent != null ? t.parent.name + "/" + t.name : t.name;

        private void Begin(string k, Transform cp, bool continuing)
        {
            pendingKey = null; key = k;
            origin = cp.position;
            circuit = cp.GetComponentInParent<Day3Circuit>();
            if (!routes.TryGetValue(k, out ops) && !routes.TryGetValue(cp.name, out ops))
            {
                ops = null; finished = true;
                Log($"no route for [{k}]");
                return;
            }
            // A Day1/Day2 checkpoint crossed during autoplay keeps the actual position and inventory.
            if (progress.IsDebugFlightActive)
                progress.EndGodMode(cp.position);
            else if (checkpointRoute)
            {
                float startTolerance = cp.name == "Start" ? 3f : 0.3f;
                if (!continuing && Vector2.Distance(motor.Position, cp.position) > startTolerance)
                    progress.Respawn();
            }
            else if (Vector2.Distance(motor.Position, cp.position) > 0.02f || motor.Velocity.sqrMagnitude > 0.01f)
                motor.Relocate(cp.position);
            day3?.RestartRoomObjects();
            respawnPending = false;
            selected = null; selectedSurface = null; selectedHitbox = null;
            StopSteering();
            leapStarted = false;
            index = 0; opStarted = false; finished = false; move = 0f; jumpHold = 0f; holdingJump = false; segmentTime = 0f; segmentStart = Time.fixedTimeAsDouble; traceTimer = 0f; idle = 0f;
            Log($"start [{k}]");
        }

        private bool AdvanceDialogue()
        {
            talkTimer -= Time.fixedDeltaTime;
            bool talking = false;
            foreach (var player in narratives)
            {
                if (player == null || !player.IsPlaying) continue;
                talking = true;
                if (talkTimer <= 0f) player.Advance();
            }
            if (talking && talkTimer <= 0f) talkTimer = 0.2f;
            return talking;
        }

        private void Step(float dt)
        {
            int guard = 0;
            while (!finished && guard++ < 16)
            {
                if (index >= ops.Count) { finished = true; StopSteering(); Log($"done [{key}]"); return; }
                Op op = ops[index];
                if (!opStarted) { opStarted = true; opTime = 0f; }
                else opTime += dt;
                if (opTime > StepTimeout)
                {
                    Log($"STUCK [{key}] line {op.line}: {op.name} {string.Join(" ", op.args)} at {Rel(motor.Position)}");
                    finished = true; StopSteering(); return;
                }
                if (!Run(op)) return;
                index++; opStarted = false;
            }
        }

        private Vector2 Rel(Vector2 p) => p - origin;

        // Returns true when the op is complete and the next one may run this same step.
        private bool Run(Op op)
        {
            Vector2 p = Rel(motor.Position), v = motor.Velocity;
            switch (op.name)
            {
                case "left": StopSteering(); move = -1f; return true;
                case "right": StopSteering(); move = 1f; return true;
                case "stop": StopSteering(); return true;
                case "move": StopSteering(); move = Mathf.Clamp(F(op, 0), -1f, 1f); return true;
                case "world": origin = Vector2.zero; return true;
                case "walk":
                    SetAim(F(op, 0));
                    return Mathf.Abs(F(op, 0) - p.x) < 0.12f && motor.IsGrounded;
                case "aim": SetAim(F(op, 0)); return true;
                case "leap": return Leap(F(op, 0), op.args.Length > 1 ? (int)F(op, 1) : 0);
                case "climb":
                    if (!leapStarted && shape.bounds.min.y - origin.y >= F(op, 1)) return true;
                    return Leap(F(op, 0), op.args.Length > 2 ? (int)F(op, 2) : 0);
                case "select": return SelectObject(string.Join(" ", op.args));
                case "follow":
                    following = true;
                    followLead = F(op, 0);
                    followMinimum = op.args.Length > 1 ? F(op, 1) : float.NegativeInfinity;
                    return true;
                case "track":
                {
                    // track step x0 x1 …: follow a recorded x path sampled every `step` seconds (proportional hold)
                    float stepT = F(op, 0); int count = op.args.Length - 1;
                    // aim a little ahead: speed changes take time (air control is 29.7 u/s²)
                    float u = (opTime + 0.03f) / stepT; int i = Mathf.Min((int)u, count - 1);
                    float target = i + 1 < count ? Mathf.Lerp(F(op, i + 1), F(op, i + 2), u - i) : F(op, count);
                    float slope = i + 1 < count ? (F(op, i + 2) - F(op, i + 1)) / stepT : 0f;
                    // feed-forward the path's speed (a run is 5.78 u/s) and correct the position error
                    move = Mathf.Clamp(slope / 5.78125f + (target - p.x) * 8f, -1f, 1f);
                    if (Mathf.Abs(move) < 0.02f) move = 0f;
                    return opTime >= stepT * (count - 1);
                }
                case "steer":
                {
                    // steer X s: for s seconds hold toward x, letting go inside 0.375 (the web plans' stair helper)
                    float dx = F(op, 0) - p.x;
                    move = dx > 0.375f ? 1f : dx < -0.375f ? -1f : 0f;
                    return opTime >= F(op, 1);
                }
                case "go":
                {
                    float dx = F(op, 0) - p.x;
                    float brake = v.x * v.x / 100f + 0.04f;
                    if (Mathf.Abs(dx) <= brake && Mathf.Sign(dx) == Mathf.Sign(v.x) || Mathf.Abs(dx) < 0.06f) move = 0f;
                    else move = Mathf.Sign(dx);
                    return Mathf.Abs(dx) < 0.15f && Mathf.Abs(v.x) < 0.3f;
                }
                case "run":
                {
                    float dx = F(op, 0) - p.x;
                    if (opTime == 0f) { StopSteering(); move = Mathf.Sign(dx); }
                    return Mathf.Abs(dx) < 0.05f || Mathf.Sign(dx) != Mathf.Sign(move);
                }
                case "jump":
                    // Pressed at once, like a player: the motor's coyote time and jump buffer decide.
                    input.Press("Jump");
                    jumpHold = op.args.Length > 0 ? F(op, 0) : 0.45f;
                    return true;
                case "hold": holdingJump = true; return true;     // jump key down (no press)
                case "release": holdingJump = false; jumpHold = 0f; return true;
                case "fart": input.Press("Sober"); return true;
                case "drink": input.Press("Drink"); return true;
                case "press": input.Press(op.args[0]); return true;
                case "wait": return opTime >= F(op, 0);
                case "at": return segmentTime >= F(op, 0) - 1e-4f; // absolute time since the route began, as recorded
                case "sync":
                {
                    // sync T X d: a recorded input given while running along the ground at x = X (direction d).
                    // Fire when the body reaches X (early or late) and re-align the clock to T, so drift cannot pile up.
                    float t = F(op, 0), x = F(op, 1), d = F(op, 2);
                    bool reached = d > 0f ? p.x >= x : p.x <= x;
                    if (!reached && segmentTime < t + 0.3f) return false;
                    segmentTime = t; segmentStart = Time.fixedTimeAsDouble - t; return true;
                }
                case "land": return opTime > 0f && motor.IsGrounded; // one step, so a jump pressed this step has left the ground
                case "peak": return opTime > 0.02f && v.y <= 0f;
                case "shutter":
                    foreach (var shutter in Day3Shutter.Active)
                        if (day3 != null && shutter.transform.IsChildOf(day3.CurrentRoomSpawn.parent) &&
                            Mathf.Abs(Rel(shutter.transform.position).x - F(op, 0)) < 0.05f)
                            return !shutter.Slab.enabled && shutter.TimeUntilClosing >= (op.args.Length > 1 ? F(op, 1) : 0f);
                    return false;
                case "until":
                {
                    string e = op.args[0];
                    int i = e.IndexOfAny(new[] { '<', '>' });
                    float value = float.Parse(e[(i + 1)..], CultureInfo.InvariantCulture);
                    string name = e[..i];
                    float actual = name switch
                    {
                        "x" => p.x, "y" => p.y, "vx" => v.x, "vy" => v.y, "grade" => character != null ? character.Grade : 0,
                        "world" => character != null ? character.WorldGrade : 0,
                        "feet" => shape.bounds.min.y - origin.y,
                        "checkpoint" => RouteSpawn.position.x - origin.x,
                        "ox" => selected != null ? Rel(selected.position).x : float.NaN,
                        "oy" => selected != null ? Rel(selected.position).y : float.NaN,
                        "ovx" => selectedSurface?.Velocity.x ?? float.NaN,
                        "ovy" => selectedSurface?.Velocity.y ?? float.NaN,
                        "powered" => selectedHitbox != null && selectedHitbox.isActiveAndEnabled ? 1f : 0f,
                        "cx" => Cart(out _).x, "cvx" => CartVelocity(), "carry" => motor.Carry,
                        "sensed" => circuit != null && circuit.Sensed ? 1f : 0f,
                        _ => float.NaN
                    };
                    return e[i] == '<' ? actual < value : actual > value;
                }
                case "log": Log(string.Join(" ", op.args)); return true;
                case "end": index = ops.Count; return true;
                default: Log($"unknown op '{op.name}' line {op.line}"); return true;
            }
        }

        private void StopSteering()
        {
            aimX = null;
            following = false;
            move = 0f;
        }

        private void SetAim(float x)
        {
            aimX = x;
            following = false;
        }

        private void SteerTo(float x)
        {
            float speed = motor.MoveSpeed;
            float targetVelocity = Mathf.Clamp((x - Rel(motor.Position).x) * 12f, -speed, speed);
            move = Mathf.Clamp((targetVelocity - motor.Carry) / speed, -1f, 1f);
        }

        private bool Leap(float target, int boosts)
        {
            SetAim(target);
            if (!leapStarted)
            {
                if (!motor.IsGrounded) return false;
                leapStarted = true;
                opTime = 0f;
                lastBoost = float.NegativeInfinity;
                boostsLeft = boosts;
                holdingJump = true;
                input.Press("Jump");
                return false;
            }
            if (opTime > 0.15f && motor.IsGrounded)
            {
                if (boostsLeft > 0) return false;
                leapStarted = false;
                holdingJump = false;
                return true;
            }
            if (boostsLeft > 0 && opTime > 0.20f && opTime - lastBoost > 0.21f &&
                motor.Velocity.y <= 1f && character.Grade > 0)
            {
                int previousGrade = character.Grade;
                input.Press("Sober");
                if (character.Grade < previousGrade)
                {
                    lastBoost = opTime;
                    boostsLeft--;
                }
            }
            return false;
        }

        private bool SelectObject(string name)
        {
            foreach (var candidate in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene != progress.gameObject.scene ||
                    (candidate.name != name && KeyOf(candidate) != name)) continue;
                selected = candidate;
                selectedSurface = selected.GetComponent<IPlatformSurface>();
                selectedHitbox = selected.GetComponent<Collider2D>();
                return true;
            }
            Log($"STUCK [{key}]: no scene object named '{name}'");
            SetActive(false);
            return false;
        }

        // The moving cart nearest the body: its position relative to the checkpoint, and its velocity.
        private Vector2 Cart(out Vector2 velocity)
        {
            ShuttlePlatform2D best = null; float bestDistance = float.MaxValue;
            foreach (var cart in carts)
            {
                if (cart == null || !cart.isActiveAndEnabled) continue;
                float d = ((Vector2)cart.transform.position - motor.Position).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = cart; }
            }
            velocity = best != null ? best.Velocity : Vector2.zero;
            return best != null ? Rel(best.transform.position) : new Vector2(float.NaN, float.NaN);
        }

        private float CartVelocity() { Cart(out Vector2 velocity); return velocity.x; }

        private static float F(Op op, int i) => float.Parse(op.args[i], CultureInfo.InvariantCulture);

        private void LoadRoutes()
        {
            string scene = SceneManager.GetActiveScene().name;
            if (routeScene == scene) return;
            routeScene = scene;
            routes.Clear();
            var text = Resources.Load<TextAsset>("Autopilot/" + scene);
            if (text == null) { Log($"no route file for {scene}"); return; }
            List<Op> current = null;
            string[] lines = text.text.Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                string line = lines[n];
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line[..hash];
                line = line.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { routes[line[1..^1].Trim()] = current = new List<Op>(); continue; }
                if (current == null) continue;
                // Several ops may share a line, separated by ';'.
                foreach (string part in line.Split(';'))
                {
                    string[] words = part.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length == 0) continue;
                    current.Add(new Op { name = words[0].ToLowerInvariant(), args = words[1..], line = n + 1 });
                }
            }
            Log($"loaded {routes.Count} routes for {scene}");
        }

        private void Log(string message)
        {
            Status = message;
            Debug.Log("[AUTO] " + message);
            Report?.Invoke(message);
        }

        private void OnGUI()
        {
            if (!Active) return;
            GUI.Label(new Rect(16, Screen.height - 40, 900, 30), "自動通關中　P 取消　" + Status);
        }
    }
}
