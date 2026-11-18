using System;
using UnityEngine;
using UnityEngine.Events;

namespace OverMyDeadBody.Abilities
{
    // Extensible receiver: guards can subclass this to apply knockback instead of disappearing.
    public class SkillImpactTarget : MonoBehaviour
    {
        [SerializeField] private bool chargeBreaks = true;
        [SerializeField] private bool ascendBreaks = true;
        [SerializeField] private Collider2D[] surfaces = Array.Empty<Collider2D>();
        [SerializeField] private Renderer[] visuals = Array.Empty<Renderer>();
        [SerializeField] private UnityEvent onBroken = new();
        [SerializeField] private UnityEvent onRestored = new();
        public bool IsBroken { get; private set; }
        protected virtual void Awake()
        {
            if (surfaces.Length == 0) surfaces = GetComponentsInChildren<Collider2D>(true);
            if (visuals.Length == 0) visuals = GetComponentsInChildren<Renderer>(true);
        }
        public virtual bool TryImpact(CharacterAbilityController character, SkillImpactKind kind)
        {
            if ((kind == SkillImpactKind.Charge && !chargeBreaks) || (kind == SkillImpactKind.Ascend && !ascendBreaks)) return false;
            if (IsBroken) return true;
            IsBroken = true;
            character.RequestFx(AbilityFxCues.Impact, transform.position, Vector2.up);
            foreach (Collider2D surface in surfaces) if (surface != null) surface.enabled = false;
            foreach (Renderer visual in visuals) if (visual != null) visual.enabled = false;
            onBroken.Invoke();
            return true;
        }
        public void Restore()
        {
            IsBroken = false;
            foreach (Collider2D surface in surfaces) if (surface != null) surface.enabled = true;
            foreach (Renderer visual in visuals) if (visual != null) visual.enabled = true;
            onRestored.Invoke();
        }
    }
}
