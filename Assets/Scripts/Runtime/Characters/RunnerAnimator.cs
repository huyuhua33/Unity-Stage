using System.Collections;
using UniRx;
using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public sealed class RunnerAnimator : MonoBehaviour
    {
        [SerializeField] private PlatformerMotor motor;
        [SerializeField] private CharacterAbilityController character;
        [SerializeField] private AnimationClip drink;
        [SerializeField] private AnimationClip fart;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int HazardId = Animator.StringToHash("Hazard");
        private static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
        private static readonly int ActionId = Animator.StringToHash("Action");
        private static readonly int ElectrocutedState = Animator.StringToHash("Base Layer.Electrocuted");
        private static readonly int GlassDeathState = Animator.StringToHash("Base Layer.Glass Death");
        private static readonly int FallDeathState = Animator.StringToHash("Base Layer.Fall Death");
        private static readonly int ImpactDeathState = Animator.StringToHash("Base Layer.Impact Death");
        private static readonly int DrownState = Animator.StringToHash("Base Layer.Drowning");
        private static readonly int FallState = Animator.StringToHash("Base Layer.Fall");
        private const int CollapseAction = 3;
        private readonly CompositeDisposable subscriptions = new();
        private Animator animator;
        private SpriteRenderer spriteRenderer;
        private int previousGrade;
        private float actionUntil;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (character == null) character = GetComponentInParent<CharacterAbilityController>();
        }

        private void OnEnable()
        {
            motor.Grounded.Subscribe(isGrounded => animator.SetBool(GroundedId, isGrounded)).AddTo(subscriptions);
            if (character == null) return;
            previousGrade = character.Grade;
            character.GradeChanged += OnGradeChanged;
            character.FxRequested += OnFxRequested;
            character.SkillEnded += OnSkillEnded;
            character.RuntimeReset += ResetPresentation;
        }

        private void OnDisable()
        {
            subscriptions.Clear();
            if (character == null) return;
            character.GradeChanged -= OnGradeChanged;
            character.FxRequested -= OnFxRequested;
            character.SkillEnded -= OnSkillEnded;
            character.RuntimeReset -= ResetPresentation;
            ResetPresentation();
        }

        internal void ClearHazardState()
        {
            ResetPresentation();
            animator.SetInteger(HazardId, 0);
        }

        internal IEnumerator PlayHazardAnimation(CharacterHazardKind kind, float fallbackSeconds, System.Func<bool> skipRequested)
        {
            var (stateId, hazard) = kind switch
            {
                CharacterHazardKind.Electricity => (ElectrocutedState, 1),
                CharacterHazardKind.BrokenGlass => (GlassDeathState, 2),
                CharacterHazardKind.Fall => (FallDeathState, 3),
                CharacterHazardKind.Drown => (DrownState, 5),
                _ => (ImpactDeathState, 4)
            };
            ResetPresentation();
            animator.SetInteger(HazardId, hazard);
            return PlayState(stateId, fallbackSeconds, skipRequested);
        }

        internal IEnumerator PlayCollapseAnimation()
        {
            ResetPresentation();
            animator.SetInteger(ActionId, CollapseAction);
            return PlayState(FallState, 0.15f, null);
        }

        internal void EndCollapseAnimation()
        {
            if (animator != null && animator.GetInteger(ActionId) == CollapseAction) ResetPresentation();
        }

        private IEnumerator PlayState(int stateId, float fallbackSeconds, System.Func<bool> skipRequested)
        {
            if (animator.isActiveAndEnabled && animator.HasState(0, stateId))
                animator.Play(stateId, 0, 0f);

            float fallbackAt = Time.time + fallbackSeconds;
            while (true)
            {
                yield return null;
                if (skipRequested?.Invoke() == true) yield break;
                if (animator != null && animator.isActiveAndEnabled && animator.isInitialized)
                {
                    AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                    if (state.fullPathHash == stateId)
                    {
                        if (state.normalizedTime >= 1f) yield break;
                        continue;
                    }
                }

                // Continue the sequence if the visual has no playable state.
                if (Time.time >= fallbackAt) yield break;
            }
        }

        private void OnGradeChanged(int grade)
        {
            int direction = grade.CompareTo(previousGrade);
            previousGrade = grade;
            // Lowering a grade plays nothing here; K's fart arrives as its own Fart fx cue.
            if (direction > 0) PlayAction(drink, 1);
        }

        // Narrative presentation does not change grade or schedule a second world-state update.
        public float PlayDrinkPresentation()
        {
            PlayAction(drink, 1);
            return drink != null ? drink.length : 0f;
        }

        private void OnFxRequested(AbilityFxEvent cue)
        {
            if (cue.Cue == AbilityFxCues.Fart) PlayAction(fart, 2);
        }

        private void OnSkillEnded(string id, bool cancelled)
        {
            if (cancelled && animator.GetInteger(ActionId) == 2) ResetPresentation();
        }

        private void PlayAction(AnimationClip clip, int action)
        {
            if (!character.isActiveAndEnabled || !motor.isActiveAndEnabled ||
                !character.Body.simulated || animator.GetInteger(HazardId) != 0) return;
            if (clip == null) return;
            if (action == 2 && animator.GetInteger(ActionId) == 2)
                animator.Play("Fart", 0, 0f);
            animator.SetInteger(ActionId, action);
            actionUntil = Time.time + clip.length;
        }

        private void ResetPresentation()
        {
            actionUntil = 0f;
            if (character != null) previousGrade = character.Grade;
            if (animator != null) animator.SetInteger(ActionId, 0);
        }

        private void Update()
        {
            float speed = motor.AnimationHorizontalSpeed;
            animator.SetFloat(SpeedId, Mathf.Abs(speed));
            animator.SetFloat(VerticalSpeedId, motor.Velocity.y);
            if (actionUntil > 0f && Time.time >= actionUntil) ResetPresentation();

            if (Mathf.Abs(speed) > 0.1f)
                spriteRenderer.flipX = speed < 0f;
        }
    }
}
