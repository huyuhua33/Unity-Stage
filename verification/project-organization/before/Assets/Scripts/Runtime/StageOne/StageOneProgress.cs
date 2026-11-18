using UniRx;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(PlatformerMotor), typeof(PlatformerInput))]
    [RequireComponent(typeof(CapsuleCollider2D))]
    public sealed class StageOneProgress : MonoBehaviour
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
        private readonly Collider2D[] solidOverlap = new Collider2D[1];
        private readonly CompositeDisposable subscriptions = new();
        private PlatformerMotor player;
        private PlatformerInput input;
        private Rigidbody2D body;
        private CapsuleCollider2D capsule;
        private Vector2 capsuleSize;
        private ContactFilter2D solidFilter;
        private Transform checkpoint;
        private int checkpointOrder;
        private string checkpointObjective;
        private bool completed;
        private bool godModeActive;
        private ILevelBounds levelBounds;
        private CharacterHazardResponse reaction;

        private void Awake()
        {
            player = GetComponent<PlatformerMotor>();
            input = GetComponent<PlatformerInput>();
            body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            reaction = GetComponent<CharacterHazardResponse>();
            levelBounds = levelCamera as ILevelBounds;
            if (levelBounds == null && Camera.main != null)
                levelBounds = Camera.main.GetComponent<ILevelBounds>();

            Vector3 scale = transform.lossyScale;
            capsuleSize = Vector2.Scale(capsule.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
            solidFilter.useTriggers = false;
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
            if (godModeActive)
                EndGodMode(checkpoint.position);
        }

        private void Update()
        {
            if (!godModeActive)
                return;

            float speed = input.SprintHeld ? boostedFlightSpeed : flightSpeed;
            Vector2 direction = Vector2.ClampMagnitude(input.Direction, 1f);
            Vector2 position = levelBounds.ClampToLevel(
                body.position + direction * (speed * Time.deltaTime), capsuleSize * 0.5f);
            body.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
        }

        private void FixedUpdate()
        {
            if (reaction != null && reaction.IsReacting) return;
            if (player.Position.y < fallLimit)
                Respawn();
        }

        public void SetCheckpoint(int order, Transform spawn, string nextObjective)
        {
            if (completed || godModeActive || (reaction != null && reaction.IsReacting) || order <= checkpointOrder)
                return;

            checkpointOrder = order;
            checkpoint = spawn;
            checkpointObjective = nextObjective;
            objective.text = checkpointObjective;
        }

        public void Complete()
        {
            if (completed || godModeActive || (reaction != null && reaction.IsReacting))
                return;

            completed = true;
            player.enabled = false;
            player.Respawn(player.Position);
            completionBanner.SetActive(true);
            onCompleted.Invoke();
        }

        public void SetRoomCheckpoint(Transform spawn, string nextObjective)
        {
            if (completed || godModeActive || spawn == null) return;
            checkpoint = spawn;
            checkpointObjective = nextObjective;
            objective.text = checkpointObjective;
        }

        public void Respawn()
        {
            if (completed || godModeActive)
                return;

            player.Respawn(checkpoint.position);
            onRespawn.Invoke();
        }

        public void ReceiveHazard(CharacterHazardKind kind)
        {
            if (completed || godModeActive || (reaction != null && reaction.IsReacting)) return;
            if (reaction != null && reaction.TryReact(kind, Respawn)) return;
            Respawn();
        }

        private void Restart()
        {
            if (reaction != null) reaction.CancelReaction();
            if (godModeActive)
                EndGodMode(start.position);

            completed = false;
            player.enabled = true;
            completionBanner.SetActive(false);
            checkpoint = start;
            checkpointOrder = 0;
            checkpointObjective = openingObjective;
            objective.text = checkpointObjective;
            Respawn();
        }

        private void ToggleGodMode()
        {
            if (completed || levelBounds == null || (reaction != null && reaction.IsReacting))
                return;

            if (godModeActive)
            {
                Vector2 center = body.position + (Vector2)transform.TransformVector(capsule.offset);
                // Leave a small tolerance so standing on a surface counts as clear.
                Vector2 testSize = Vector2.Max(capsuleSize - Vector2.one * 0.02f, Vector2.one * 0.01f);
                if (Physics2D.OverlapCapsule(center, testSize, capsule.direction, body.rotation,
                    solidFilter, solidOverlap) > 0)
                {
                    objective.text = "先飛到空曠處，再按 G";
                    return;
                }

                EndGodMode(body.position);
                return;
            }

            godModeActive = true;
            player.Respawn(body.position);
            player.enabled = false;
            body.simulated = false;
            objective.text = FlightHint;
        }

        private void EndGodMode(Vector2 position)
        {
            godModeActive = false;
            body.simulated = true;
            player.Respawn(position);
            player.enabled = true;
            objective.text = checkpointObjective;
        }
    }
}
