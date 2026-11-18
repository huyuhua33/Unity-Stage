using System;
using UniRx;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Mechanics/Air Jump")]
    public sealed class AirJumpMechanicDefinition : MechanicDefinition
    {
        public override CharacterMechanic CreateRuntime(CharacterAbilityController character) => new Runtime(character);
        private sealed class Runtime : CharacterMechanic
        {
            private IDisposable subscription;
            public Runtime(CharacterAbilityController character) : base(character) { }
            public override void OnAdded()
            {
                Character.Motor.AirJumpEnabled = true;
                subscription = Character.Motor.AirJumped.Subscribe(_ =>
                    Character.RequestFx(AbilityFxCues.Fart, Character.Body.position, Vector2.down));
            }
            public override void Dispose()
            {
                subscription?.Dispose();
                subscription = null;
                Character.Motor.AirJumpEnabled = false;
            }
        }
    }
}
