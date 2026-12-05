using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Day3/Bottle Loop")]
    public sealed class Day3LoopMechanicDefinition : MechanicDefinition
    {
        [SerializeField, Min(0f)] private float worldDelay = 0.8f;
        [SerializeField, Range(1, 3)] private int bottleCapacity = 2;

        public override CharacterMechanic CreateRuntime(CharacterAbilityController character) => new Runtime(character, worldDelay, bottleCapacity);

        private sealed class Runtime : CharacterMechanic, ICharacterGradeControl
        {
            private readonly Queue<(float at, int grade)> changes = new();
            private readonly float delay;
            private readonly int capacity;
            private float clock;
            public Runtime(CharacterAbilityController character, float delay, int capacity) : base(character)
            {
                this.delay = delay;
                this.capacity = capacity;
            }
            public override void OnAdded() => Reset();
            public override void Reset()
            {
                changes.Clear();
                clock = 0f;
                Character.SetGrade(0, capacity);
                Character.SetWorldPending(false);
                Character.PublishWorldStage(0);
            }
            public bool TrySetGrade(int grade, out string reason)
            {
                reason = null;
                if (grade < 0 || grade > Character.GradeLimit)
                {
                    reason = $"目前最多可帶 {Character.GradeLimit} 瓶酒。";
                    return false;
                }
                if (grade == Character.Grade) return true;
                Character.SetGrade(grade, capacity);
                changes.Enqueue((clock + delay, grade > 0 ? 1 : 0));
                Character.SetWorldPending(true, changes.Peek().grade);
                return true;
            }
            public override bool HandleAction(string action)
            {
                if (action != "Sober") return false;
                if (Character.Grade > 0) TrySetGrade(Character.Grade - 1, out _);
                return true;
            }
            public override void Tick(float seconds)
            {
                clock += seconds;
                while (changes.Count > 0 && changes.Peek().at <= clock)
                    Character.PublishWorldStage(changes.Dequeue().grade);
                Character.SetWorldPending(changes.TryPeek(out var next), next.grade);
            }
            public override void Dispose()
            {
                changes.Clear();
                Character.SetWorldPending(false);
            }
        }
    }
}
