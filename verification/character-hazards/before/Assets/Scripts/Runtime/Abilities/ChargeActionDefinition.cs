using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Actions/Charge")]
    public sealed class ChargeActionDefinition : SkillActionDefinition
    {
        [SerializeField, Min(0f)] private float speed = 10.9375f;
        [SerializeField, Min(0f)] private float seconds = 0.7f;
        [SerializeField, Min(0f)] private float airFloatSeconds = 0.5f;
        [SerializeField, Min(0f)] private float carryHeight = 1.25f;

        public override bool CanStart(SkillContext context, out string reason)
        {
            bool clear = context.Character.Physics.ClearDistance(Vector2.up, carryHeight) >= carryHeight - 0.02f;
            reason = clear ? null : "頭頂空間不足，無法衝刺。";
            return clear;
        }
        public override SkillExecution CreateExecution(SkillContext context) => new Runtime(context, this);

        private sealed class Runtime : MotionActionExecution
        {
            private readonly ChargeActionDefinition data;
            private readonly bool airborne;
            public Runtime(SkillContext context, ChargeActionDefinition data) : base(context)
            {
                this.data = data;
                airborne = !context.Motor.IsGrounded;
                context.Character.Physics.Move(Vector2.up * data.carryHeight);
                context.Body.linearVelocity = Vector2.zero;
                context.PlayFx(AbilityFxCues.Charge, Vector2.left * context.Facing);
            }
            public override void Tick(float seconds)
            {
                Elapsed += seconds;
                bool supported = Context.Character.Physics.ClearDistance(Vector2.down, data.carryHeight + 0.04f) < data.carryHeight + 0.03f;
                bool floating = supported || (airborne && Elapsed <= data.airFloatSeconds);
                Context.Body.gravityScale = floating ? 0f : OriginalGravity;
                Vector2 direction = Vector2.right * Context.Facing;
                float distance = data.speed * seconds;
                float clear = Context.Character.Physics.ClearDistance(direction, distance + 0.03f, SkillImpactKind.Charge);
                Context.Body.linearVelocity = new Vector2(Context.Facing * Mathf.Min(data.speed, clear / seconds), floating ? 0f : Context.Body.linearVelocity.y);
                Complete = Elapsed >= data.seconds || clear < distance;
                if (Complete) Context.PlayFx(AbilityFxCues.ChargeEnd, Vector2.left * Context.Facing);
            }
        }
    }
}
