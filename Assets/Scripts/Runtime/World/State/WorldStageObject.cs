using System;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    // Keep this observer active; put the stage's content on a separate child object.
    [DisallowMultipleComponent]
    public sealed class WorldStageObject : MonoBehaviour
    {
        [SerializeField] private CharacterAbilityController character;
        [SerializeField] private GameObject content;
        [SerializeField, Range(0, 3)] private int minimumGrade = 1;
        [SerializeField, Range(0, 3)] private int maximumGrade = 3;
        [SerializeField] private bool showOutline = true;
        [SerializeField, Min(0f)] private float soberTransitionDelay;
        private Collider2D[] solids = Array.Empty<Collider2D>();
        private readonly Collider2D[] overlaps = new Collider2D[32];
        private ContactFilter2D filter;
        private bool desired, deferred;
        private bool initialized, subscribed;
        private float applyAt;
        public bool IsDeferred => deferred;
        public CharacterAbilityController Character => character;
        public GameObject Content => content;
        public bool ShowOutline => showOutline;
        public event Action<bool> VisibilityChanged;

        public bool IsVisibleAtGrade(int grade) => grade >= minimumGrade && grade <= maximumGrade;

        private void Awake()
        {
            if (content == null || content == gameObject) return;
            solids = content.GetComponentsInChildren<Collider2D>(true);
            filter.useTriggers = false;
            initialized = true;
        }
        private void OnEnable() => Subscribe();
        private void Subscribe()
        {
            if (!initialized || character == null || content == null || content == gameObject) return;
            if (!subscribed)
            {
                character.WorldStageChanged += OnWorldStageChanged;
                if (soberTransitionDelay > 0f) character.RuntimeReset += ResetStage;
                subscribed = true;
            }
            ResetStage();
        }
        private void OnDisable() => Unsubscribe();
        private void Unsubscribe()
        {
            if (character != null)
            {
                if (subscribed)
                {
                    character.WorldStageChanged -= OnWorldStageChanged;
                    character.RuntimeReset -= ResetStage;
                }
                character.SetWorldDeferred(this, false);
            }
            subscribed = false;
            deferred = false;
            applyAt = 0f;
        }
        public void BindTarget(CharacterAbilityController target)
        {
            if (character != target)
            {
                Unsubscribe();
                character = target;
            }
            if (isActiveAndEnabled) Subscribe();
        }
        public void SetStage(int grade)
        {
            applyAt = 0f;
            desired = IsVisibleAtGrade(grade);
            TryApply();
        }

        private void ResetStage() => SetStage(character.WorldGrade);

        private void OnWorldStageChanged(int grade)
        {
            if (grade == 0 && soberTransitionDelay > 0f && content.activeSelf != IsVisibleAtGrade(grade))
            {
                desired = IsVisibleAtGrade(grade);
                if (applyAt == 0f) applyAt = Time.time + soberTransitionDelay;
                return;
            }
            SetStage(grade);
        }

        private void FixedUpdate()
        {
            if (applyAt != 0f)
            {
                if (Time.time < applyAt) return;
                applyAt = 0f;
                TryApply();
            }
            else if (deferred) TryApply();
        }
        public void TryApply()
        {
            if (applyAt != 0f || character == null || content == null || content == gameObject) return;
            deferred = desired && !content.activeSelf && IsOccupied();
            character.SetWorldDeferred(this, deferred);
            if (!deferred && content.activeSelf != desired)
            {
                content.SetActive(desired);
                VisibilityChanged?.Invoke(desired);
            }
        }
        private bool IsOccupied()
        {
            foreach (Collider2D solid in solids)
            {
                if (solid == null || solid.isTrigger) continue;
                Vector2 localSize, offset;
                if (solid is BoxCollider2D box) { localSize = box.size; offset = box.offset; }
                else if (solid is CapsuleCollider2D capsule) { localSize = capsule.size; offset = capsule.offset; }
                else
                {
                    // Non-primitive collision should use authored per-cell BoxCollider2D blockers.
                    // Refuse to materialise an unsupported solid rather than overlap an actor.
                    return true;
                }
                Vector3 scale = solid.transform.lossyScale;
                Vector2 size = Vector2.Max(Vector2.Scale(localSize, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y))) - Vector2.one * 0.02f, Vector2.one * 0.001f);
                int count = Physics2D.OverlapBox(solid.transform.TransformPoint(offset), size,
                    solid.transform.eulerAngles.z, filter, overlaps);
                if (count == overlaps.Length) return true; // A saturated buffer cannot prove that the cell is clear.
                for (int i = 0; i < count; i++)
                {
                    Collider2D other = overlaps[i];
                    if (other.transform.IsChildOf(content.transform)) continue;
                    if (other.attachedRigidbody != null && other.attachedRigidbody.simulated) return true;
                }
            }
            return false;
        }
    }
}
