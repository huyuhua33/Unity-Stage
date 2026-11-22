using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Mechanics/Drunk Grade")]
    public sealed class DrunkGradeMechanicDefinition : MechanicDefinition
    {
        [SerializeField, Range(1, 3)] private int maximumGrade = 3;
        [SerializeField, Range(0, 3)] private int initialGrade;
        [SerializeField] private string increaseAction = "Drink";
        [SerializeField] private string decreaseAction = "Sober";

        public override CharacterMechanic CreateRuntime(CharacterAbilityController character) =>
            new Runtime(character, this);

        private sealed class Runtime : CharacterMechanic, ICharacterGradeControl
        {
            private readonly DrunkGradeMechanicDefinition data;

            public Runtime(CharacterAbilityController character, DrunkGradeMechanicDefinition data) : base(character) =>
                this.data = data;

            public override void OnAdded() => Reset();
            public override void Reset() => Character.SetGrade(data.initialGrade, data.maximumGrade);

            public override bool HandleAction(string action)
            {
                int delta = action == data.increaseAction ? 1 : action == data.decreaseAction ? -1 : 0;
                if (delta == 0)
                    return false;

                int next = Mathf.Clamp(Character.Grade + delta, 0, data.maximumGrade);
                TrySetGrade(next, out _);
                return true;
            }

            public bool TrySetGrade(int grade, out string reason)
            {
                reason = null;
                if (grade < 0 || grade > data.maximumGrade)
                {
                    reason = "醉階超過目前開放的範圍。";
                    return false;
                }

                if (grade == Character.Grade)
                    return true;

                if (Character.IsGradeChangeBlocked)
                {
                    reason = "目前的技能動作尚未允許切換醉階。";
                    return false;
                }

                // K spends a bottle immediately; terrain follows the latest lower grade later.
                if (Character.IsWorldPending && grade > Character.Grade)
                {
                    reason = "世界切換期間暫時不能增加醉度。";
                    return false;
                }

                Character.SetGrade(grade, data.maximumGrade);
                return true;
            }

            public override void Dispose() => Character.SetGrade(0, 0);
        }
    }
}
