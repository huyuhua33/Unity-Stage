using System;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerInput))]
    public sealed class PlatformerInput : MonoBehaviour
    {
        public Vector2 Direction { get; private set; }
        public float Move
        {
            get
            {
                var keyboard = Keyboard.current;
                bool stepping = !IsOverridden && keyboard != null && keyboard.ctrlKey.isPressed &&
                    (keyboard.leftArrowKey.isPressed || keyboard.rightArrowKey.isPressed);
                return stepping ? 0f : Direction.x;
            }
        }
        public bool SprintHeld { get; private set; }
        public bool JumpHeld { get; private set; }
        public IObservable<Unit> JumpPressed => jumpPressed;
        public IObservable<Unit> RestartPressed => restartPressed;
        public IObservable<Unit> GodModePressed => godModePressed;
        // Skills and mechanics subscribe to action names, independently of keyboard/gamepad bindings.
        public IObservable<string> ActionPressed => actionPressed;

        private readonly Subject<Unit> jumpPressed = new();
        private readonly Subject<Unit> restartPressed = new();
        private readonly Subject<Unit> godModePressed = new();
        private readonly Subject<string> actionPressed = new();

        private PlayerInput playerInput;

        // Autopilot (P) drives the same signals as the keyboard; while it is on, device input is ignored.
        public bool IsOverridden { get; private set; }
        public void SetOverride(bool value)
        {
            IsOverridden = value;
            Direction = Vector2.zero; JumpHeld = SprintHeld = false;
        }
        public void Feed(float move, bool jumpHeld)
        {
            if (!IsOverridden || !isActiveAndEnabled) return;
            Direction = new Vector2(move, 0f); JumpHeld = jumpHeld;
        }
        // Day5 autopilot also holds up/down to aim a throw.
        public void Feed(Vector2 direction, bool jumpHeld)
        {
            if (!IsOverridden || !isActiveAndEnabled) return;
            Direction = direction; JumpHeld = jumpHeld;
        }
        public void Press(string action)
        {
            if (!IsOverridden || !isActiveAndEnabled) return;
            actionPressed.OnNext(action);
            if (action == "Jump") jumpPressed.OnNext(Unit.Default);
            else if (action == "Restart") restartPressed.OnNext(Unit.Default);
        }

        private void Awake() => playerInput = GetComponent<PlayerInput>();

        private void OnEnable()
        {
            ApplyKeyboardBindings();
            KeyboardBindings.Changed += ApplyKeyboardBindings;
            playerInput.onActionTriggered += OnActionTriggered;
        }

        private void ApplyKeyboardBindings() => KeyboardBindings.SyncPlayer(playerInput);

        private void OnDisable()
        {
            playerInput.onActionTriggered -= OnActionTriggered;
            KeyboardBindings.Changed -= ApplyKeyboardBindings;
            Direction = Vector2.zero;
            SprintHeld = false;
            JumpHeld = false;
        }

        private void OnActionTriggered(InputAction.CallbackContext context)
        {
            if (IsOverridden) return;
            if (context.performed) actionPressed.OnNext(context.action.name);
            switch (context.action.name)
            {
                case "Move":
                    Direction = context.ReadValue<Vector2>();
                    break;
                case "Sprint":
                    SprintHeld = context.ReadValueAsButton();
                    break;
                case "Jump":
                    JumpHeld = context.ReadValueAsButton();
                    if (context.performed) jumpPressed.OnNext(Unit.Default);
                    break;
                case "Restart" when context.performed:
                    restartPressed.OnNext(Unit.Default);
                    break;
                case "ToggleGodMode" when context.performed:
                    godModePressed.OnNext(Unit.Default);
                    break;
            }
        }
    }
}
