using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Mechanics/Delayed World Stage")]
    public sealed class DelayedWorldMechanicDefinition : MechanicDefinition
    {
        [SerializeField, Min(0f)] private float delaySeconds = 0.8f;

        public override CharacterMechanic CreateRuntime(CharacterAbilityController character) =>
            new Runtime(character, delaySeconds);

        private sealed class Runtime : CharacterMechanic
        {
            private readonly float delay;
            private float remaining;
            private int target;
            private bool pending;

            public Runtime(CharacterAbilityController character, float delay) : base(character) =>
                this.delay = Mathf.Max(0f, delay);

            public override void OnAdded()
            {
                Character.GradeChanged += OnGradeChanged;
                Reset();
            }

            private void OnGradeChanged(int grade)
            {
                // Extra carrying capacity does not add another world stage.
                target = Mathf.Min(grade, Character.BaseMaximumGrade);
                remaining = delay;
                pending = true;
                Character.SetWorldPending(true, target);
                if (delay == 0f)
                    Commit();
            }

            public override void Tick(float seconds)
            {
                if (!pending)
                    return;

                remaining -= seconds;
                if (remaining <= 0.00001f)
                    Commit();
            }

            private void Commit()
            {
                pending = false;
                Character.SetWorldPending(false);
                Character.PublishWorldStage(target);
            }

            public override void Reset()
            {
                target = Mathf.Min(Character.Grade, Character.BaseMaximumGrade);
                Commit();
            }

            public override void Dispose()
            {
                Character.GradeChanged -= OnGradeChanged;
                pending = false;
                Character.SetWorldPending(false);
                Character.PublishWorldStage(0);
            }
        }
    }
}
