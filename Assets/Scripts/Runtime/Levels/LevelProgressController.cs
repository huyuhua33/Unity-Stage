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

        private const string FlightHint = "無敵飛行　Shift 加速　G 關閉";
        private readonly CompositeDisposable subscriptions = new();
        private PlatformerMotor player;
        private PlatformerInput input;
        private Transform checkpoint;
        private int checkpointOrder;
        private string checkpointObjective;
        private bool completed;
        private CharacterDebugFlight debugFlight;
        private CharacterHazardResponse reaction;
        private Abilities.CharacterAbilityController character;

        public bool IsDebugFlightActive => debugFlight != null && debugFlight.IsActive;
        public bool IsCompleted => completed;
        public Transform Checkpoint => checkpoint;
        public bool IsReacting => reaction != null && reaction.IsReacting;
        public event Action Restarted;

        private void Awake()
        {
            player = GetComponent<PlatformerMotor>();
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
            input.RestartPressed.Subscribe(_ => Restart()).AddTo(subscriptions);
            input.GodModePressed.Subscribe(_ => ToggleGodMode()).AddTo(subscriptions);
        }

        private void OnDisable()
        {
            subscriptions.Clear();
            if (IsDebugFlightActive)
                EndGodMode(checkpoint.position);
        }

        private void Update() => debugFlight.Advance(Time.deltaTime, flightSpeed, boostedFlightSpeed);

        private void FixedUpdate()
        {
            if (reaction != null && reaction.IsReacting) return;
            if (player.Position.y < fallLimit)
                ReceiveHazard(CharacterHazardKind.Fall);
        }

        public void SetCheckpoint(int order, Transform spawn, string nextObjective)
        {
            if (completed || IsDebugFlightActive || (reaction != null && reaction.IsReacting) || order <= checkpointOrder)
                return;

            checkpointOrder = order;
            checkpoint = spawn;
            checkpointObjective = nextObjective;
            objective.text = checkpointObjective;
        }

        public void Complete()
        {
            if (completed || IsDebugFlightActive || (reaction != null && reaction.IsReacting))
                return;

            completed = true;
            player.enabled = false;
            player.Respawn(player.Position);
            completionBanner.SetActive(true);
            onCompleted.Invoke();
        }

        public void SetRoomCheckpoint(Transform spawn, string nextObjective)
        {
            if (completed || IsDebugFlightActive || spawn == null) return;
            checkpoint = spawn;
            checkpointObjective = nextObjective;
            objective.text = checkpointObjective;
        }

        public void Respawn()
        {
            if (completed || IsDebugFlightActive)
                return;

            player.Respawn(checkpoint.position);
            onRespawn.Invoke();
        }

        public void ReceiveHazard(CharacterHazardKind kind)
        {
            if (completed || IsDebugFlightActive || (reaction != null && reaction.IsReacting)) return;
            if (reaction != null && reaction.TryReact(kind, Respawn)) return;
            character?.RequestFx(Abilities.AbilityFxCues.Death, player.Position, Vector2.zero);
            Respawn();
        }

        private void Restart()
        {
            if (reaction != null) reaction.CancelReaction();
            if (IsDebugFlightActive)
                EndGodMode(start.position);

            completed = false;
            player.enabled = true;
            completionBanner.SetActive(false);
            checkpoint = start;
            checkpointOrder = 0;
            checkpointObjective = openingObjective;
            objective.text = checkpointObjective;
            Respawn();
            Restarted?.Invoke();
        }

        private void ToggleGodMode()
        {
            if (completed || (reaction != null && reaction.IsReacting))
                return;

            if (IsDebugFlightActive)
            {
                if (!debugFlight.TryStop())
                {
                    objective.text = "先飛到空曠處，再按 G";
                    return;
                }

                objective.text = checkpointObjective;
                return;
            }

            if (debugFlight.TryStart())
                objective.text = FlightHint;
        }

        private void EndGodMode(Vector2 position)
        {
            debugFlight.Stop(position);
            objective.text = checkpointObjective;
        }
    }
}
