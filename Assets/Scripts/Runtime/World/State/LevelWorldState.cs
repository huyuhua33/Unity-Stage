using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody.Abilities
{
    // The character owns the state; a level only binds its terrain observers to that character.
    [DefaultExecutionOrder(-50), DisallowMultipleComponent]
    public sealed class LevelWorldState : MonoBehaviour
    {
        [SerializeField] private CharacterAbilityController character;
        public CharacterAbilityController Character => character;

        private void OnEnable() => RefreshBindings();
        private void Start() => RefreshBindings();

        private void OnDisable()
        {
            foreach (var observer in GetComponentsInChildren<WorldStageObject>(true))
                observer.BindTarget(null);
        }

        public void BindTarget(CharacterAbilityController target)
        {
            character = target;
            RefreshBindings();
        }

        public void RefreshBindings()
        {
            if (character == null) character = FindSceneCharacter(gameObject.scene);
            foreach (var observer in GetComponentsInChildren<WorldStageObject>(true))
                observer.BindTarget(character);
        }

        internal static CharacterAbilityController FindSceneCharacter(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            CharacterAbilityController result = null;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var actor in root.GetComponentsInChildren<CharacterAbilityController>(true))
            {
                if (!actor.isActiveAndEnabled) continue;
                if (result != null) return null; // Multiple actors require an explicit target.
                result = actor;
            }
            return result;
        }
    }
}
