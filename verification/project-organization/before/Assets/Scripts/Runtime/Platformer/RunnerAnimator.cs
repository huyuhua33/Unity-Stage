using UniRx;
using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public sealed class RunnerAnimator : MonoBehaviour
    {
        [SerializeField] private PlatformerMotor motor;
        [SerializeField] private CharacterAbilityController character;
        [SerializeField] private AnimationClip drink;
        [SerializeField] private AnimationClip fart;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int HazardId = Animator.StringToHash("Hazard");
        private static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
        private static readonly int ActionId = Animator.StringToHash("Action");
        private readonly CompositeDisposable subscriptions = new();
        private Animator animator;
        private SpriteRenderer spriteRenderer;
        private int previousGrade;
        private float actionUntil;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (character == null) character = GetComponentInParent<CharacterAbilityController>();
        }

        private void OnEnable()
        {
            motor.Grounded.Subscribe(isGrounded => animator.SetBool(GroundedId, isGrounded)).AddTo(subscriptions);
            if (character == null) return;
            previousGrade = character.Grade;
            character.GradeChanged += OnGradeChanged;
            character.RuntimeReset += ResetPresentation;
        }

        private void OnDisable()
        {
            subscriptions.Clear();
            if (character == null) return;
            character.GradeChanged -= OnGradeChanged;
            character.RuntimeReset -= ResetPresentation;
            ResetPresentation();
        }

        public void SetHazardState(CharacterHazardKind kind)
        {
            ResetPresentation();
            animator.SetInteger(HazardId, (int)kind);
        }

        private void OnGradeChanged(int grade)
        {
            int direction = grade.CompareTo(previousGrade);
            previousGrade = grade;
            // Disabling the controller or freezing for a hazard must not start a drink/sober pose.
            if (direction == 0 || !character.isActiveAndEnabled || !motor.isActiveAndEnabled ||
                !character.Body.simulated || animator.GetInteger(HazardId) != 0) return;
            AnimationClip clip = direction > 0 ? drink : fart;
            if (clip == null) return;
            animator.SetInteger(ActionId, direction > 0 ? 1 : 2);
            actionUntil = Time.time + clip.length;
        }

        private void ResetPresentation()
        {
            actionUntil = 0f;
            if (character != null) previousGrade = character.Grade;
            if (animator != null) animator.SetInteger(ActionId, 0);
        }

        private void Update()
        {
            float speed = motor.Velocity.x;
            animator.SetFloat(SpeedId, Mathf.Abs(speed));
            animator.SetFloat(VerticalSpeedId, motor.Velocity.y);
            if (actionUntil > 0f && Time.time >= actionUntil) ResetPresentation();

            if (Mathf.Abs(speed) > 0.1f)
                spriteRenderer.flipX = speed < 0f;
        }
    }
}
