using System;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    public interface ICharacterGradeControl
    {
        bool TrySetGrade(int grade, out string reason);
    }

    public abstract class MechanicDefinition : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField, Tooltip("Optional: only one mechanic may own this capability on an actor.")]
        private string exclusiveChannel;
        public string Id => id;
        public string ExclusiveChannel => exclusiveChannel;
        public abstract CharacterMechanic CreateRuntime(CharacterAbilityController character);
    }

    public abstract class CharacterMechanic : IDisposable
    {
        protected CharacterAbilityController Character { get; }
        protected CharacterMechanic(CharacterAbilityController character) => Character = character;
        public virtual void OnAdded() { }
        public virtual void Tick(float seconds) { }
        public virtual void Reset() { }
        public virtual bool HandleAction(string action) => false;
        public virtual void Dispose() { }
    }
}
