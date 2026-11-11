using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public sealed class RunnerAnimator : MonoBehaviour
    {
        [SerializeField] private PlatformerMotor motor;

        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int Grounded = Animator.StringToHash("Grounded");
        private Animator animator;
        private SpriteRenderer spriteRenderer;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void Update()
        {
            float speed = motor.Velocity.x;
            animator.SetFloat(Speed, Mathf.Abs(speed));
            animator.SetBool(Grounded, motor.IsGrounded);

            if (Mathf.Abs(speed) > 0.1f)
                spriteRenderer.flipX = speed < 0f;
        }
    }
}
