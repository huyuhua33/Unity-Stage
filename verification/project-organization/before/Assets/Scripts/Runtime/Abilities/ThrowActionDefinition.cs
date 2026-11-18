using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Actions/Throw")]
    public sealed class ThrowActionDefinition : SkillActionDefinition
    {
        // Web prototype pixels / 64 pixels per Unity unit. Unity y points up.
        [SerializeField, Min(0f)] private float liftHeight = 1.3125f;
        [SerializeField, Min(0.01f)] private float liftRise = 0.12f;
        [SerializeField, Min(0f)] private float liftSeconds = 0.22f;
        [SerializeField] private Vector2 throwVelocity = new(10f, 15f);
        [SerializeField, Min(0f)] private float steering = 14.0625f;
        [SerializeField, Min(0f)] private float requiredHeadroom = 1.3125f;
        [SerializeField, Min(1f)] private float maximumFlightSeconds = 8f;

        public override bool CanStart(SkillContext context, out string reason)
        {
            bool clear = context.Character.Physics.ClearDistance(Vector2.up, requiredHeadroom) >= requiredHeadroom - 0.02f;
            reason = clear ? null : "頭頂空間不足，醉影扛不起來。";
            return clear;
        }
        public override SkillExecution CreateExecution(SkillContext context) => new Runtime(context, this);

        private sealed class Runtime : MotionActionExecution
        {
            private readonly ThrowActionDefinition data;
            private readonly Vector2 origin;
            private bool released;
            public override bool BlocksGradeChange => !released;
            public Runtime(SkillContext context, ThrowActionDefinition data) : base(context)
            {
                this.data = data;
                origin = context.Body.position;
                context.Body.gravityScale = 0f;
                context.Body.linearVelocity = Vector2.zero;
                context.PlayFx(AbilityFxCues.Lift, Vector2.up);
            }
            public override void Tick(float seconds)
            {
                Elapsed += seconds;
                if (!released)
                {
                    float rise = 1f - Mathf.Pow(1f - Mathf.Clamp01(Elapsed / data.liftRise), 3f);
                    Vector2 target = origin + Vector2.up * (data.liftHeight * rise);
                    Context.Character.Physics.Move(target - Context.Body.position);
                    if (Elapsed < data.liftSeconds) return;
                    released = true;
                    Context.Body.gravityScale = OriginalGravity;
                    Context.Body.linearVelocity = new Vector2(Context.Facing * data.throwVelocity.x, data.throwVelocity.y);
                    Context.PlayFx(AbilityFxCues.Throw, new Vector2(-Context.Facing, -0.5f));
                    return;
                }
                Vector2 velocity = Context.Body.linearVelocity;
                float direction = Context.Character.MoveInput;
                if (Mathf.Abs(direction) > 0.01f)
                    velocity.x = Mathf.MoveTowards(velocity.x, Mathf.Sign(direction) * Mathf.Max(data.throwVelocity.x, Mathf.Abs(velocity.x)), data.steering * seconds);
                Context.Body.linearVelocity = velocity;
                Complete = (Elapsed > data.liftSeconds + 0.05f && Context.Motor.IsGrounded && velocity.y <= 0.1f) || Elapsed >= data.maximumFlightSeconds;
            }
        }
    }
}
