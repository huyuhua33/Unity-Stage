using System;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
    public sealed class GameplayHud : MonoBehaviour
    {
        [SerializeField] private CharacterAbilityController character;

        public CharacterAbilityController Character { get; private set; }
        public event Action<CharacterAbilityController> CharacterChanged;

        private void OnEnable() => ResolveCharacter();

        private void Start()
        {
            if (Character == null) ResolveCharacter();
        }

        private void OnDisable() => SetCharacter(null);

        public void BindTarget(CharacterAbilityController target)
        {
            character = target;
            ResolveCharacter();
        }

        private void ResolveCharacter()
        {
            if (!isActiveAndEnabled) return;
            SetCharacter(character != null ? character : LevelWorldState.FindSceneCharacter(gameObject.scene));
        }

        private void SetCharacter(CharacterAbilityController target)
        {
            if (ReferenceEquals(Character, target)) return;
            Character = target;
            CharacterChanged?.Invoke(target);
        }
    }
}
