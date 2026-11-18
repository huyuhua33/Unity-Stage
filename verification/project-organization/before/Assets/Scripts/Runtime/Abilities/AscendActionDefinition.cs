using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Actions/Ascend")]
    public sealed class AscendActionDefinition : SkillActionDefinition
    {
        [SerializeField, Min(0f)] private float upwardSpeed = 18.75f;
        [SerializeField, Min(0f)] private float seconds = 0.45f;
        [SerializeField, Range(0f, 1f)] private float horizontalKeep = 0.4f;
        public override SkillExecution CreateExecution(SkillContext context) => new Runtime(context, this);

        private sealed class Runtime : MotionActionExecution
        {
            private readonly AscendActionDefinition data;
            public Runtime(SkillContext context, AscendActionDefinition data) : base(context)
            {
                this.data = data;
                context.Body.linearVelocity = new Vector2(context.Body.linearVelocity.x * data.horizontalKeep, data.upwardSpeed);
                context.PlayFx(AbilityFxCues.Ascend, Vector2.down);
            }
            public override void Tick(float seconds)
            {
                Elapsed += seconds;
                Context.Character.Physics.ClearDistance(Vector2.up, Mathf.Max(0f, Context.Body.linearVelocity.y * seconds) + 0.05f, SkillImpactKind.Ascend);
                Complete = Elapsed >= data.seconds;
            }
        }
    }
}
