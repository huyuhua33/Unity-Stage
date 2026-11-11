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
        public float Move => Direction.x;
        public bool SprintHeld { get; private set; }
        public IObservable<Unit> JumpPressed => jumpPressed;
        public IObservable<Unit> RestartPressed => restartPressed;
        public IObservable<Unit> GodModePressed => godModePressed;

        private readonly Subject<Unit> jumpPressed = new();
        private readonly Subject<Unit> restartPressed = new();
        private readonly Subject<Unit> godModePressed = new();

        private PlayerInput playerInput;

        private void Awake() => playerInput = GetComponent<PlayerInput>();

        private void OnEnable() => playerInput.onActionTriggered += OnActionTriggered;

        private void OnDisable()
        {
            playerInput.onActionTriggered -= OnActionTriggered;
            Direction = Vector2.zero;
            SprintHeld = false;
        }

        private void OnActionTriggered(InputAction.CallbackContext context)
        {
            switch (context.action.name)
            {
                case "Move":
                    Direction = context.ReadValue<Vector2>();
                    break;
                case "Sprint":
                    SprintHeld = context.ReadValueAsButton();
                    break;
                case "Jump" when context.performed:
                    jumpPressed.OnNext(Unit.Default);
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
