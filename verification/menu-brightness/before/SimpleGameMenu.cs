using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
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
        [SerializeField] private TMP_Text unlimitedJumpsLabel;
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private UnityEvent restartInPlace = new();

        private static SimpleGameMenu activeMenu;
        private InputAction menuAction;
        private bool restorePlayerInput;
        private float previousTimeScale;
        private int closedAtFrame = -1;

        public bool IsOpen => overlay != null && overlay.activeSelf;
        public static bool HandlesEscape => activeMenu != null;
        public static bool BlocksGameplayInput => HandlesEscape && (activeMenu.IsOpen || activeMenu.closedAtFrame == Time.frameCount);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMenu() => activeMenu = null;

        private void Awake()
        {
            // Keep this action independent of gameplay input so Esc also works with the menu open.
            menuAction = new InputAction("ToggleMenu", InputActionType.Button, "<Keyboard>/escape");
            menuAction.performed += _ => Toggle();
        }

        private void OnEnable()
        {
            activeMenu = this;
            menuAction.Enable();
        }

        private void OnDisable()
        {
            menuAction?.Disable();
            CloseOverlay();
            if (activeMenu == this) activeMenu = null;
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
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            overlay.SetActive(true);
            mainPanel.SetActive(true);
            controlsPanel.SetActive(false);
            RefreshJumpModeLabel();
            Select(continueButton);
        }

        public void Close()
        {
            if (!SceneFlowManager.IsLoading) CloseOverlay();
        }

        private void CloseOverlay()
        {
            if (!IsOpen) return;
            overlay.SetActive(false);
            closedAtFrame = Time.frameCount;
            Time.timeScale = previousTimeScale;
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

        public void ToggleUnlimitedJumps()
        {
            PlatformerMotor.UnlimitedJumps = !PlatformerMotor.UnlimitedJumps;
            RefreshJumpModeLabel();
        }

        public void RestartLevel()
        {
            if (SceneFlowManager.IsLoading) return;
            if (restartInPlace.GetPersistentEventCount() > 0)
            {
                Close();
                restartInPlace.Invoke();
            }
            else
            {
                // Restore time and input when the old scene's menu is disabled.
                SceneFlowManager.TryLoadScene(gameObject.scene.path);
            }
        }

        private void RefreshJumpModeLabel()
        {
            if (unlimitedJumpsLabel != null)
                unlimitedJumpsLabel.text = PlatformerMotor.UnlimitedJumps ? "UNLIMITED JUMPS  /  ON" : "UNLIMITED JUMPS  /  OFF";
        }

        private static void Select(UnityEngine.UI.Button button)
        {
            if (EventSystem.current != null && button != null)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }
}
