using System;
using UniRx;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Events;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(PlatformerMotor), typeof(PlatformerInput))]
    [RequireComponent(typeof(BoxCollider2D))]
    [MovedFrom(true, "OverMyDeadBody", "Assembly-CSharp", "StageOneProgress")]
    public sealed class LevelProgressController : MonoBehaviour
    {
        [SerializeField] private Transform start;
        [SerializeField] private float fallLimit = -1f;
        [SerializeField] private Text objective;
        [SerializeField] private string openingObjective;
        [SerializeField] private GameObject completionBanner;
        [SerializeField] private UnityEvent onRespawn = new();
        [SerializeField, Tooltip("Invoked once when the exit is reached. Connect a scene loader to continue to the next day.")]
        private UnityEvent onCompleted = new();

        [Header("God Mode")]
        [SerializeField, Tooltip("Shared RoomCameraController that provides the playable level bounds.")]
        private MonoBehaviour levelCamera;
        [SerializeField, Min(1f)] private float flightSpeed = 20f;
        [SerializeField, Min(1f)] private float boostedFlightSpeed = 36f;

        private const string FlightHint = "無敵飛行　Shift 加速　G 關閉　R 回存點";
        private readonly CompositeDisposable subscriptions = new();
        private PlatformerMotor player;
        private BoxCollider2D hurtbox;
        internal Rect HurtArea
        {
            get
            {
                var bounds = hurtbox.bounds;
                return Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
            }
        }

        internal bool TouchesHazard(Collider2D hazard)
        {
            var distance = hurtbox.Distance(hazard);
            return distance.isValid && distance.distance <= 0f;
        }
        private Rigidbody2D body;
        private PlatformerInput input;
        private Transform checkpoint;
        private Transform checkpointArea;
        private float roomFloorY;
        private int checkpointOrder;
        private string checkpointObjective;
        private bool completed;
        private float contactHazardGraceUntil;
        private float lastDeathFixedTime = -1f;
        private CharacterDebugFlight debugFlight;
        private CharacterHazardResponse reaction;
        private Abilities.CharacterAbilityController character;

        public bool IsDebugFlightActive => debugFlight != null && debugFlight.IsActive;
        // Day5: a thrown Jimmy ignores most hazards (Day5Launcher sets this).
        public static System.Func<CharacterHazardKind, bool> HazardShield;
        public bool IsCompleted => completed;
        public Transform Checkpoint => checkpoint;
        internal Transform StartCheckpoint => start;
        public string RoomId { get; private set; }
        // The short pause between dying and the checkpoint respawn.
        public bool IsDying => reaction != null && reaction.IsDying;
        public event Action<Transform> CheckpointChanged;
        internal event Action Completed;
        internal event Action<Vector2> FlightPositionUpdated;

        private void Awake()
        {
            player = GetComponent<PlatformerMotor>();
            body = GetComponent<Rigidbody2D>();
            var solid = GetComponent<BoxCollider2D>();
            var sensor = new GameObject("Hurtbox") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            sensor.transform.SetParent(transform, false);
            hurtbox = sensor.AddComponent<BoxCollider2D>();
            hurtbox.isTrigger = true;
            hurtbox.excludeLayers = ~0;
            hurtbox.callbackLayers = 0;
            hurtbox.offset = solid.offset;
            hurtbox.edgeRadius = solid.edgeRadius * 0.8f;
            // Include the original rounded edge when scaling the outer dimensions.
            hurtbox.size = Vector2.Scale(solid.size + Vector2.one * (2f * solid.edgeRadius),
                new Vector2(0.9f, 0.8f)) - Vector2.one * (2f * hurtbox.edgeRadius);
            input = GetComponent<PlatformerInput>();
            reaction = GetComponent<CharacterHazardResponse>();
            character = GetComponent<Abilities.CharacterAbilityController>();
            ILevelBounds levelBounds = levelCamera as ILevelBounds;
            if (levelBounds == null && Camera.main != null)
                levelBounds = Camera.main.GetComponent<ILevelBounds>();

            debugFlight = new CharacterDebugFlight(player, input, levelBounds);
            checkpoint = start;
            checkpointObjective = openingObjective;
        }

        private void OnEnable()
        {
            input.RestartPressed.Subscribe(_ => RetryCheckpoint()).AddTo(subscriptions);
            input.GodModePressed.Subscribe(_ => ToggleGodMode()).AddTo(subscriptions);
        }

        private void OnDisable()
        {
            subscriptions.Clear();
            if (IsDebugFlightActive)
                EndGodMode(checkpoint.position);
        }

        private void Update()
        {
            if (!IsDebugFlightActive) return;

            var hits = debugFlight.Advance(Time.deltaTime, flightSpeed, boostedFlightSpeed);
            FlightPositionUpdated?.Invoke(player.Position);
            for (int i = 0; i < hits.Count; i++)
            {
                var collider = hits[i].collider;
                if (collider != null && collider.isTrigger && collider.TryGetComponent(out LevelTrigger trigger))
                    trigger.ActivateCheckpoint(this);
            }
        }

        private void FixedUpdate()
        {
            if (contactHazardGraceUntil > 0f && Time.time >= contactHazardGraceUntil)
            {
                contactHazardGraceUntil = 0f;
                // Resume trigger checks even if the Runner settled and fell asleep in a trap.
                body.WakeUp();
            }

            if (player.Position.y < roomFloorY + fallLimit)
                ReceiveHazard(CharacterHazardKind.Fall);
        }

        public void SetCheckpoint(int order, Transform spawn, string nextObjective)
        {
            if (!isActiveAndEnabled || completed || spawn == null || order <= checkpointOrder)
                return;

            checkpointOrder = order;
            checkpointObjective = nextObjective;
            if (!IsDebugFlightActive && objective != null) objective.text = checkpointObjective;
            AssignCheckpoint(spawn);
        }

        internal void JumpToNumberedCheckpoint(LevelTrigger marker)
        {
            checkpointOrder = marker != null ? marker.CheckpointOrder : 0;
            checkpointObjective = marker != null ? marker.CheckpointObjective : openingObjective;
            AssignCheckpoint(marker != null ? marker.CheckpointSpawn : start);
            if (objective != null) objective.text = checkpointObjective;
            Respawn();
        }

        public void Complete()
        {
            if (completed || IsDebugFlightActive)
                return;

            completed = true;
            player.enabled = false;
            player.Respawn(player.Position);
            completionBanner.SetActive(true);
            GameSfx.Play("clear"); LevelMusic.Duck(0.2f, 1.6f);
            Completed?.Invoke();
            onCompleted.Invoke();
        }

        public void SetRoomCheckpoint(Transform spawn, string nextObjective, float floorY, Transform area = null, string roomId = null)
        {
            if (completed || spawn == null) return;
            RoomId = roomId;
            checkpointArea = area;
            checkpointObjective = nextObjective;
            roomFloorY = floorY;
            if (!IsDebugFlightActive && objective != null) objective.text = checkpointObjective;
            AssignCheckpoint(spawn);
        }

        public void ActivateRoomCheckpoint(Transform spawn)
        {
            if (!isActiveAndEnabled || completed || spawn == null || checkpointArea == null)
                return;

            if (spawn.IsChildOf(checkpointArea))
                AssignCheckpoint(spawn);
        }

        private void AssignCheckpoint(Transform spawn)
        {
            if (checkpoint == spawn)
                return;

            bool first = checkpoint == null;
            checkpoint = spawn;
            if (!first && Time.timeSinceLevelLoad > 0.5f) GameSfx.Play("checkpoint");
            CheckpointChanged?.Invoke(spawn);
        }

        public void Respawn()
        {
            if (completed) return;

            contactHazardGraceUntil = 0f;
            if (IsDebugFlightActive)
                EndGodMode(checkpoint.position);
            else
                player.Respawn(checkpoint.position);
            GameSfx.Play("respawn");
            onRespawn.Invoke();
        }

        public void ReceiveHazard(CharacterHazardKind kind)
        {
            if (completed || IsDebugFlightActive || IsDying) return;
            if (kind != CharacterHazardKind.Fall && Time.time < contactHazardGraceUntil) return;
            if (HazardShield?.Invoke(kind) == true) return;
            // Respawn is instant, but colliders keep their old bounds until the next physics step: a train car or beam
            // still checking in this step would kill the runner again at the checkpoint (and leave a second corpse there).
            if (Time.fixedTime == lastDeathFixedTime) return;
            lastDeathFixedTime = Time.fixedTime;
            Hurt?.Invoke(kind);
            if (kind == CharacterHazardKind.Fall) GameFeel.Shake(0.1f, 0.2f);
            else { GameFeel.HitStop(0.04f); GameFeel.Shake(0.18f, 0.22f); GameFeel.Pulse(0.7f, 0.22f, new Color(0.6f, 0.05f, 0.1f), 0.28f); GameFeel.ZoomPunch(0.025f, 0.2f); }
            // The character's own death sound still plays; these add what killed it.
            GameSfx.Play(kind switch { CharacterHazardKind.Electricity => "death.zap", CharacterHazardKind.BrokenGlass => "death.glass", CharacterHazardKind.Fall => "death.fall", _ => "death.hit" });
            LevelMusic.Duck(0.35f, 0.9f);
            if (reaction != null && reaction.TryReact(kind, Respawn)) return;
            Vector2 at = player.Position;
            Respawn();
            character?.RequestFx(Abilities.AbilityFxCues.Death, at, Vector2.zero);
        }

        /// Debug hook (autopilot traces): what just killed the runner.
        public static event System.Action<CharacterHazardKind> Hurt;

        internal void SetContactHazardGraceUntil(float until) => contactHazardGraceUntil = until;

        public void RetryCheckpoint()
        {
            if (SceneFlowManager.IsLoading) return;

            if (completed)
            {
                completed = false;
                player.enabled = true;
                completionBanner.SetActive(false);
            }
            Respawn();
        }

        private void ToggleGodMode()
        {
            if (completed || SimpleGameMenu.BlocksGameplayInput)
                return;

            if (IsDebugFlightActive)
            {
                if (!debugFlight.TryStop())
                {
                    if (objective != null) objective.text = "先飛到空曠處，再按 G";
                    return;
                }

                if (objective != null) objective.text = checkpointObjective;
                return;
            }

            if (debugFlight.TryStart())
            {
                LeaderboardRun.Invalidate();
                if (objective != null) objective.text = FlightHint;
            }
        }

        internal void EndGodMode(Vector2 position)
        {
            debugFlight.Stop(position);
            if (objective != null) objective.text = checkpointObjective;
        }
    }
}
