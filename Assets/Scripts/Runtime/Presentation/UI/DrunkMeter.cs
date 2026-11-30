using System;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [DisallowMultipleComponent, RequireComponent(typeof(UnityEngine.UI.Image))]
    public sealed class DrunkMeter : MonoBehaviour
    {
        [Serializable]
        private struct SpriteSet
        {
            [Min(1)] public int capacity;
            public Sprite[] grades;
        }

        [SerializeField] private SpriteSet[] spriteSets = Array.Empty<SpriteSet>();

        private GameplayHud hud;
        private CharacterAbilityController bound;
        private UnityEngine.UI.Image image;

        private void Awake()
        {
            image = GetComponent<UnityEngine.UI.Image>();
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
            if (bound != null) bound.GradeChanged -= ShowGrade;
            bound = target;
            if (bound != null) bound.GradeChanged += ShowGrade;
            ShowGrade(bound != null ? bound.Grade : 0);
        }

        private void ShowGrade(int grade)
        {
            Sprite sprite = bound != null ? SpriteFor(bound.MaximumGrade, grade) : null;
            image.enabled = sprite != null;
            if (sprite == null || image.sprite == sprite) return;

            image.sprite = sprite;
            var rect = image.rectTransform;
            float width = rect.rect.height * (sprite.rect.width / sprite.rect.height);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        private Sprite SpriteFor(int capacity, int grade)
        {
            foreach (var set in spriteSets)
            {
                if (set.capacity == capacity && set.grades != null && grade >= 0 && grade < set.grades.Length)
                    return set.grades[grade];
            }
            return null;
        }
    }
}
