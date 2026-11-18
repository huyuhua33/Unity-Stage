using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Mechanics/Air Jump")]
    public sealed class AirJumpMechanicDefinition : MechanicDefinition
    {
        public override CharacterMechanic CreateRuntime(CharacterAbilityController character) => new Runtime(character);
        private sealed class Runtime : CharacterMechanic
        {
            public Runtime(CharacterAbilityController character) : base(character) { }
            public override void OnAdded() => Character.Motor.AirJumpEnabled = true;
            public override void Dispose() => Character.Motor.AirJumpEnabled = false;
        }
    }
}
