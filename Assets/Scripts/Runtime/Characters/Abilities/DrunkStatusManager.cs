using System;
using UnityEngine;
using UnityEngine.Events;

namespace OverMyDeadBody.Abilities
{
    public enum DrunkState
    {
        Sober = 0,
        Drunk1 = 1,
        Drunk2 = 2,
        Drunk3 = 3
    }

    // A per-character facade, or a scene manager with an explicit target. No second grade store.
    [DefaultExecutionOrder(50), DisallowMultipleComponent]
    public sealed class DrunkStatusManager : MonoBehaviour
    {
        [Serializable]
        public sealed class StateEvent : UnityEvent<DrunkState> { }

        [SerializeField, Tooltip("Assign a character, or place this component on the character itself.")]
        private CharacterAbilityController target;
        [SerializeField] private StateEvent onStateChanged = new();
        [SerializeField] private StateEvent onWorldStateChanged = new();

        private CharacterAbilityController boundTarget;
        private DrunkState lastState, lastWorldState;

        public CharacterAbilityController Target => target;
        public bool IsBound => target != null;
        public DrunkState CurrentState => target != null ? (DrunkState)target.Grade : DrunkState.Sober;
        public DrunkState WorldState => target != null ? (DrunkState)target.WorldGrade : DrunkState.Sober;
        public DrunkState MaximumState => target != null ? (DrunkState)target.MaximumGrade : DrunkState.Sober;
        public bool IsTransitioning => target != null && target.IsWorldPending;
        public string LastDenial { get; private set; }

        public event Action<DrunkState> StateChanged;
        public event Action<DrunkState> WorldStateChanged;

        private void Awake()
        {
            if (target == null)
                target = GetComponent<CharacterAbilityController>();
        }

        private void OnEnable() => Subscribe();
        private void OnDisable() => Unsubscribe();

        public void BindTarget(CharacterAbilityController character)
        {
            Unsubscribe();
            target = character;
            LastDenial = null;
            if (isActiveAndEnabled)
                Subscribe();
        }

        private void Subscribe()
        {
            Unsubscribe();
            if (target == null)
                return;

            boundTarget = target;
            lastState = CurrentState;
            lastWorldState = WorldState;
            boundTarget.GradeChanged += OnGrade;
            boundTarget.WorldStageChanged += OnWorld;
            StateChanged?.Invoke(lastState);
            onStateChanged.Invoke(lastState);
            WorldStateChanged?.Invoke(lastWorldState);
            onWorldStateChanged.Invoke(lastWorldState);
        }

        private void Unsubscribe()
        {
            if (boundTarget != null)
            {
                boundTarget.GradeChanged -= OnGrade;
                boundTarget.WorldStageChanged -= OnWorld;
            }

            boundTarget = null;
        }

        private void OnGrade(int grade)
        {
            var state = (DrunkState)grade;
            if (state == lastState)
                return;

            lastState = state;
            StateChanged?.Invoke(state);
            onStateChanged.Invoke(state);
        }

        private void OnWorld(int grade)
        {
            var state = (DrunkState)grade;
            if (state == lastWorldState)
                return;

            lastWorldState = state;
            WorldStateChanged?.Invoke(state);
            onWorldStateChanged.Invoke(state);
        }

        public bool TrySetState(DrunkState state)
        {
            if (!Enum.IsDefined(typeof(DrunkState), state))
            {
                LastDenial = "未知的醉態。";
                return false;
            }

            if (!isActiveAndEnabled || target == null)
            {
                LastDenial = "請先指定角色並啟用醉態管理器。";
                return false;
            }

            if (!target.TrySetGrade((int)state))
            {
                LastDenial = target.LastDenial;
                return false;
            }

            LastDenial = null;
            return true;
        }

        // Void wrappers appear in UnityEvent dropdowns and UI button OnClick bindings.
        public void SetSober() => TrySetState(DrunkState.Sober);
        public void SetDrunk1() => TrySetState(DrunkState.Drunk1);
        public void SetDrunk2() => TrySetState(DrunkState.Drunk2);
        public void SetDrunk3() => TrySetState(DrunkState.Drunk3);
        public void SetState(int grade) => TrySetState((DrunkState)grade);
        public void Increase() => TrySetState((DrunkState)Mathf.Min((int)MaximumState, (int)CurrentState + 1));
        public void Decrease() => TrySetState((DrunkState)Mathf.Max(0, (int)CurrentState - 1));
    }
}
