using System;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    // Assets contain authoring data only. Every use creates a new execution owned by one actor.
    public abstract class SkillDefinition : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private string inputAction;
        [SerializeField] private bool oncePerAirborne = true;

        public string Id => id;
        public string DisplayName => displayName;
        public string InputAction => inputAction;
        public bool OncePerAirborne => oncePerAirborne;
        public abstract bool CanStart(SkillContext context, out string reason);
        public abstract SkillExecution CreateExecution(SkillContext context);
    }

    public abstract class SkillExecution : IDisposable
    {
        public abstract bool IsComplete { get; }
        public virtual bool BlocksGradeChange => true;
        public abstract void Tick(float seconds);
        public abstract void Dispose();
    }

    public sealed class SkillContext
    {
        public CharacterAbilityController Character { get; }
        public PlatformerMotor Motor => Character.Motor;
        public Rigidbody2D Body => Character.Body;
        public int Grade { get; }
        public int Facing { get; }

        public SkillContext(CharacterAbilityController character)
        {
            Character = character;
            Grade = character.Grade;
            Facing = character.Facing;
        }

        public void PlayFx(string cue, Vector2 direction) => Character.RequestFx(cue, Body.position, direction);
    }
}
