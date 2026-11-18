using UniRx;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public sealed class RunnerAnimator : MonoBehaviour
    {
        [SerializeField] private PlatformerMotor motor;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int HazardId = Animator.StringToHash("Hazard");
        private readonly CompositeDisposable subscriptions = new();
        private Animator animator;
        private SpriteRenderer spriteRenderer;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnEnable() =>
            motor.Grounded.Subscribe(isGrounded => animator.SetBool(GroundedId, isGrounded)).AddTo(subscriptions);

        private void OnDisable() => subscriptions.Clear();

        public void SetHazardState(CharacterHazardKind kind) => animator.SetInteger(HazardId, (int)kind);

        private void Update()
        {
            float speed = motor.Velocity.x;
            animator.SetFloat(SpeedId, Mathf.Abs(speed));

            if (Mathf.Abs(speed) > 0.1f)
                spriteRenderer.flipX = speed < 0f;
        }
    }
}
