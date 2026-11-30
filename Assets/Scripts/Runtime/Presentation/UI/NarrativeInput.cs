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
            advance = KeyboardBindings.Action("Game/DialogueAdvance");
            cancel = KeyboardBindings.Action("Game/DialogueCancel");
            interact = KeyboardBindings.Action("Game/NarrativeInteract");
        }

        private void OnEnable()
        {
            player.Started += OnStarted;
            advance.performed += Advance;
            cancel.performed += Cancel;
            interact.performed += Interact;
        }

        private void OnStarted() => startFrame = Time.frameCount;
        private void Advance(InputAction.CallbackContext context)
        {
            if (!SimpleGameMenu.BlocksGameplayInput && player.IsPlaying && Time.frameCount > startFrame) player.Advance();
        }
        private void Cancel(InputAction.CallbackContext context)
        {
            if (SimpleGameMenu.BlocksGameplayInput ||
                (SimpleGameMenu.HasActiveMenu && InputControlPath.Matches(KeyboardBindings.EscapePath, context.control))) return;
            if (player.IsPlaying && Time.frameCount > startFrame) player.Cancel();
        }
        private void Interact(InputAction.CallbackContext context)
        {
            if (!player.IsPlaying && !SimpleGameMenu.BlocksGameplayInput) InteractPressed?.Invoke();
        }

        private void OnDisable()
        {
            player.Started -= OnStarted;
            advance.performed -= Advance;
            cancel.performed -= Cancel;
            interact.performed -= Interact;
        }
    }
}
