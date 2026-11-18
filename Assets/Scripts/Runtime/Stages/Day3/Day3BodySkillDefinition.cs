using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Day3/Leave Body")]
    public sealed class Day3BodySkillDefinition : SkillDefinition
    {
        public override bool CanStart(SkillContext context, out string reason)
        {
            var body = context.Character.GetComponent<Day3BodyController>();
            bool ready = body != null && (context.Grade > 0 ? body.HasAnchor : body.BodyCount > 0);
            reason = ready ? null : "先碰到酒瓶；清醒時 B 可收回最後一具身體。";
            return ready;
        }
        public override SkillExecution CreateExecution(SkillContext context) => new Runtime(context);

        private sealed class Runtime : SkillExecution
        {
            private readonly SkillContext context;
            private bool complete;
            public Runtime(SkillContext context) => this.context = context;
            public override bool IsComplete => complete;
            public override bool BlocksGradeChange => false;
            public override void Tick(float seconds)
            {
                if (complete) return;
                context.Character.GetComponent<Day3BodyController>().UseBody();
                complete = true;
            }
            public override void Dispose() { }
        }
    }
}
