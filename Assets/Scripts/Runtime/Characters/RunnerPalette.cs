using System.Collections.Generic;
using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    // Drunk grade colours: the Animator keeps playing the normal frames; after it writes the sprite this swaps in the same
    // frame from the bottle-count palette (1 bottle teal, 2 purple). Lists are filled by CharacterPaletteInstaller.
    [DisallowMultipleComponent, DefaultExecutionOrder(1000), RequireComponent(typeof(SpriteRenderer))]
    public sealed class RunnerPalette : MonoBehaviour
    {
        [SerializeField] private CharacterAbilityController character;
        [SerializeField] private Sprite[] normal = System.Array.Empty<Sprite>();
        [SerializeField, Tooltip("1 bottle")] private Sprite[] teal = System.Array.Empty<Sprite>();
        [SerializeField, Tooltip("2 bottles")] private Sprite[] purple = System.Array.Empty<Sprite>();

        private SpriteRenderer spriteRenderer;
        private Dictionary<Sprite, int> index;
        private int fixedGrade = -1; // >= 0: a DeathCorpse copy keeps the grade the runner died with

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (character == null) character = GetComponentInParent<CharacterAbilityController>();
            BuildIndex();
        }

        private void BuildIndex()
        {
            index = new Dictionary<Sprite, int>(normal.Length);
            for (int i = 0; i < normal.Length; i++) if (normal[i] != null) index[normal[i]] = i;
        }

        internal int CurrentGrade => fixedGrade >= 0 ? fixedGrade : character != null ? character.Grade : 0;

        // A normal frame by file name, in the palette for this many bottles (0 = normal).
        internal Sprite Find(string frame, int grade)
        {
            for (int i = 0; i < normal.Length; i++)
            {
                if (normal[i] == null || normal[i].name != frame) continue;
                var palette = grade switch { 1 => teal, >= 2 => purple, _ => normal };
                return i < palette.Length && palette[i] != null ? palette[i] : normal[i];
            }
            return null;
        }

        internal void CopyFrom(RunnerPalette source, int grade)
        {
            normal = source.normal; teal = source.teal; purple = source.purple;
            fixedGrade = grade;
            BuildIndex();
        }

        private void LateUpdate()
        {
            if ((character == null && fixedGrade < 0) || spriteRenderer.sprite == null) return;
            var palette = CurrentGrade switch { 1 => teal, >= 2 => purple, _ => null };
            if (palette == null || !index.TryGetValue(spriteRenderer.sprite, out int i) || i >= palette.Length || palette[i] == null) return;
            spriteRenderer.sprite = palette[i];
        }
    }
}
