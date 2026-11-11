using System;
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
        public event Action JumpPressed;
        public event Action RestartPressed;
        public event Action GodModePressed;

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
                    JumpPressed?.Invoke();
                    break;
                case "Restart" when context.performed:
                    RestartPressed?.Invoke();
                    break;
                case "ToggleGodMode" when context.performed:
                    GodModePressed?.Invoke();
                    break;
            }
        }
    }
}
