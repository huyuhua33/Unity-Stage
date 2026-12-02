using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [DisallowMultipleComponent, RequireComponent(typeof(UnityEngine.UI.Image))]
    public sealed class DrunkScreenEffect : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image dimmer;

        private GameplayHud hud;
        private CharacterAbilityController character;
        private UnityEngine.UI.Image frame;

        private void Awake()
        {
            frame = GetComponent<UnityEngine.UI.Image>();
            hud = GetComponentInParent<GameplayHud>(true);
        }

        private void OnEnable()
        {
            if (hud != null) hud.CharacterChanged += Observe;
            Observe(hud != null ? hud.Character : null);
        }

        private void OnDisable()
        {
            if (hud != null) hud.CharacterChanged -= Observe;
            Observe(null);
        }

        private void Observe(CharacterAbilityController target)
        {
            if (character != null) character.GradeChanged -= ShowGrade;
            character = target;
            if (character != null) character.GradeChanged += ShowGrade;
            ShowGrade(character != null ? character.Grade : 0);
        }

        private void ShowGrade(int grade)
        {
            bool visible = grade > 0;
            frame.enabled = visible;
            if (dimmer != null) dimmer.enabled = visible;
        }
    }
}
