using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(NarrativePlayer))]
    public sealed class NarrativeInput : MonoBehaviour
    {
        private NarrativePlayer player;
        public event Action InteractPressed;
        private InputAction advance, cancel, interact;
        private int startFrame;

        private void Awake()
        {
            player = GetComponent<NarrativePlayer>();
            advance = new InputAction("DialogueAdvance", InputActionType.Button);
            advance.AddBinding("<Keyboard>/enter");
            advance.AddBinding("<Keyboard>/space");
            advance.AddBinding("<Mouse>/leftButton");
            advance.AddBinding("<Gamepad>/buttonSouth");
            cancel = new InputAction("DialogueCancel", InputActionType.Button);
            cancel.AddBinding("<Keyboard>/escape");
            cancel.AddBinding("<Gamepad>/buttonEast");
            interact = new InputAction("NarrativeInteract", InputActionType.Button);
            interact.AddBinding("<Keyboard>/f");
            interact.AddBinding("<Gamepad>/buttonNorth");
            interact.performed += _ => { if (!player.IsPlaying) InteractPressed?.Invoke(); };
            advance.performed += Advance;
            cancel.performed += Cancel;
        }

        private void OnEnable()
        {
            player.Started += OnStarted;
            advance.Enable();
            cancel.Enable();
            interact.Enable();
        }

        private void OnStarted() => startFrame = Time.frameCount;
        private void Advance(InputAction.CallbackContext context)
        {
            if (player.IsPlaying && Time.frameCount > startFrame) player.Advance();
        }
        private void Cancel(InputAction.CallbackContext context)
        {
            if (player.IsPlaying && Time.frameCount > startFrame) player.Cancel();
        }
        private void OnDisable()
        {
            player.Started -= OnStarted;
            advance.Disable();
            cancel.Disable();
            interact.Disable();
        }
        private void OnDestroy() { advance?.Dispose(); cancel?.Dispose(); interact?.Dispose(); }
    }
}
