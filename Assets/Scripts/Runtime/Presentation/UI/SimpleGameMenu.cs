using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class SimpleGameMenu : MonoBehaviour
    {
        [SerializeField] private GameObject overlay;
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject controlsPanel;
        [SerializeField] private UnityEngine.UI.Button continueButton;
        [SerializeField] private UnityEngine.UI.Button controlsButton;
        [SerializeField] private UnityEngine.UI.Button backButton;
        [SerializeField] private PlayerInput playerInput;

        private InputAction menuAction;
        private bool restorePlayerInput;

        public bool IsOpen => overlay != null && overlay.activeSelf;

        private void Awake()
        {
            // Keep this action independent of gameplay input so Esc also works with the menu open.
            menuAction = new InputAction("ToggleMenu", InputActionType.Button, "<Keyboard>/escape");
            menuAction.performed += _ => Toggle();
        }

        private void OnEnable() => menuAction.Enable();

        private void OnDisable()
        {
            menuAction?.Disable();
            Close();
        }

        private void OnDestroy() => menuAction?.Dispose();

        public void Toggle()
        {
            if (SceneFlowManager.IsLoading) return;
            if (!IsOpen) Open();
            else if (controlsPanel.activeSelf) ShowMain();
            else Close();
        }

        public void Open()
        {
            if (IsOpen || overlay == null || SceneFlowManager.IsLoading) return;
            restorePlayerInput = playerInput != null && playerInput.inputIsActive;
            if (restorePlayerInput) playerInput.DeactivateInput();
            overlay.SetActive(true);
            mainPanel.SetActive(true);
            controlsPanel.SetActive(false);
            Select(continueButton);
        }

        public void Close()
        {
            if (overlay != null) overlay.SetActive(false);
            if (restorePlayerInput && playerInput != null) playerInput.ActivateInput();
            restorePlayerInput = false;
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null
                && events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
        }

        public void ShowControls()
        {
            mainPanel.SetActive(false);
            controlsPanel.SetActive(true);
            Select(backButton);
        }

        public void ShowMain()
        {
            controlsPanel.SetActive(false);
            mainPanel.SetActive(true);
            Select(controlsButton);
        }

        private static void Select(UnityEngine.UI.Button button)
        {
            if (EventSystem.current != null && button != null)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }
}
