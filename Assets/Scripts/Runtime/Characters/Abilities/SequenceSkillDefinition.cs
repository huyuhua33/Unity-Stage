using System;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Sequence Skill")]
    public sealed class SequenceSkillDefinition : SkillDefinition
    {
        [Serializable]
        public sealed class GradeSequence
        {
            [Min(0)] public int minimumGrade;
            public SkillActionDefinition[] actions = Array.Empty<SkillActionDefinition>();
        }

        [SerializeField] private GradeSequence[] sequences = Array.Empty<GradeSequence>();

        public SkillActionDefinition[] ActionsForGrade(int grade)
        {
            GradeSequence selected = null;
            foreach (GradeSequence sequence in sequences)
            {
                if (sequence != null && sequence.minimumGrade <= grade &&
                    (selected == null || sequence.minimumGrade > selected.minimumGrade))
                    selected = sequence;
            }

            return selected?.actions;
        }

        public override bool CanStart(SkillContext context, out string reason)
        {
            SkillActionDefinition[] actions = ActionsForGrade(context.Grade);
            if (actions == null || actions.Length == 0)
            {
                reason = "還不夠醉，或尚未設定這一階的技能。";
                return false;
            }

            foreach (SkillActionDefinition action in actions)
            {
                if (action == null)
                {
                    reason = "技能缺少動作資產。";
                    return false;
                }
            }

            return actions[0].CanStart(context, out reason);
        }

        public override SkillExecution CreateExecution(SkillContext context) =>
            new Sequence(context, ActionsForGrade(context.Grade));

        private sealed class Sequence : SkillExecution
        {
            private readonly SkillContext context;
            private readonly SkillActionDefinition[] actions;
            private int index;
            private SkillExecution current;
            private bool cancelled;

            public override bool IsComplete => cancelled || index >= actions.Length;
            public override bool BlocksGradeChange => current?.BlocksGradeChange ?? false;

            public Sequence(SkillContext context, SkillActionDefinition[] actions)
            {
                this.context = context;
                this.actions = (SkillActionDefinition[])actions.Clone();
                BeginNext();
            }

            private void BeginNext()
            {
                if (index >= actions.Length)
                    return;

                if (!actions[index].CanStart(context, out _))
                {
                    cancelled = true;
                    return;
                }

                current = actions[index].CreateExecution(context);
            }

            public override void Tick(float seconds)
            {
                if (IsComplete)
                    return;

                current.Tick(seconds);
                if (!current.IsComplete)
                    return;

                current.Dispose();
                current = null;
                index++;
                BeginNext();
            }

            public override void Dispose()
            {
                cancelled = true;
                current?.Dispose();
                current = null;
            }
        }
    }
}
