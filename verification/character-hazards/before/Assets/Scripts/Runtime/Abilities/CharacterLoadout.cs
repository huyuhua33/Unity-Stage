using System;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Abilities/Character Loadout")]
    public sealed class CharacterLoadout : ScriptableObject
    {
        [SerializeField] private SkillDefinition[] skills = Array.Empty<SkillDefinition>();
        [SerializeField] private MechanicDefinition[] mechanics = Array.Empty<MechanicDefinition>();
        [SerializeField, Tooltip("Air jump is granted by an Air Jump mechanic instead of being permanently built into the motor.")]
        private bool manageAirJump = true;
        public SkillDefinition[] Skills => (SkillDefinition[])skills.Clone();
        public MechanicDefinition[] Mechanics => (MechanicDefinition[])mechanics.Clone();
        public bool ManageAirJump => manageAirJump;
    }
}
