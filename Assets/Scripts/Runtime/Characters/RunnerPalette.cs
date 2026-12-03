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

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (character == null) character = GetComponentInParent<CharacterAbilityController>();
            index = new Dictionary<Sprite, int>(normal.Length);
            for (int i = 0; i < normal.Length; i++) if (normal[i] != null) index[normal[i]] = i;
        }

        private void LateUpdate()
        {
            if (character == null || spriteRenderer.sprite == null) return;
            var palette = character.Grade switch { 1 => teal, >= 2 => purple, _ => null };
            if (palette == null || !index.TryGetValue(spriteRenderer.sprite, out int i) || i >= palette.Length || palette[i] == null) return;
            spriteRenderer.sprite = palette[i];
        }
    }
}
