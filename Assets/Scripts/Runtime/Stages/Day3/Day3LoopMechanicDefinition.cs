using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Day3/Bottle Loop")]
    public sealed class Day3LoopMechanicDefinition : MechanicDefinition
    {
        [SerializeField, Min(0f)] private float worldDelay = 0.8f;

        public override CharacterMechanic CreateRuntime(CharacterAbilityController character) => new Runtime(character, worldDelay);

        private sealed class Runtime : CharacterMechanic, ICharacterGradeControl
        {
            private readonly Queue<(float at, int grade)> changes = new();
            private readonly float delay;
            private float clock;
            public Runtime(CharacterAbilityController character, float delay) : base(character) => this.delay = delay;
            public override void OnAdded() => Reset();
            public override void Reset()
            {
                changes.Clear();
                clock = 0f;
                Character.SetGrade(0, 1);
                Character.SetWorldPending(false);
                Character.PublishWorldStage(0);
            }
            public bool TrySetGrade(int grade, out string reason)
            {
                reason = null;
                if (grade < 0 || grade > 1) { reason = "第三天一次只需要一口酒。"; return false; }
                if (grade == Character.Grade) return true;
                Character.SetGrade(grade, 1);
                changes.Enqueue((clock + delay, grade));
                Character.SetWorldPending(true);
                return true;
            }
            public override bool HandleAction(string action)
            {
                if (action != "Sober") return false;
                if (Character.Grade > 0) TrySetGrade(0, out _);
                return true;
            }
            public override void Tick(float seconds)
            {
                clock += seconds;
                while (changes.Count > 0 && changes.Peek().at <= clock)
                    Character.PublishWorldStage(changes.Dequeue().grade);
                Character.SetWorldPending(changes.Count > 0);
            }
            public override void Dispose()
            {
                changes.Clear();
                Character.SetWorldPending(false);
            }
        }
    }
}
