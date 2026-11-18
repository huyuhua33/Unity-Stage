using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Actions/Fart")]
    public sealed class FartActionDefinition : SkillActionDefinition
    {
        [SerializeField, Min(0f)] private float upwardSpeed = 8.75f;

        public override SkillExecution CreateExecution(SkillContext context) => new Runtime(context, upwardSpeed);

        private sealed class Runtime : MotionActionExecution
        {
            private readonly float upwardSpeed;
            private bool propelled;

            public Runtime(SkillContext context, float upwardSpeed) : base(context) => this.upwardSpeed = upwardSpeed;

            public override void Tick(float seconds)
            {
                Elapsed += seconds;
                if (!propelled)
                {
                    Vector2 velocity = Context.Body.linearVelocity;
                    velocity.y = Mathf.Max(velocity.y, upwardSpeed);
                    Context.Body.linearVelocity = velocity;
                    Context.PlayFx(AbilityFxCues.Fart, Vector2.down);
                    propelled = true;
                    return;
                }

                // Let physics leave the floor before releasing motion and the airborne-use latch.
                Complete = !Context.Motor.IsGrounded || Elapsed >= 0.1f;
            }
        }
    }
}
