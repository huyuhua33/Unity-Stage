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
        [SerializeField] private Sprite keycapSprite;
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private UnityEvent restartInPlace = new();

        private static SimpleGameMenu activeMenu;
        private InputAction menuAction;
        private KeyboardControlsPanel keyboardControls;
        private TMP_Text navigationHint;
        private bool restorePlayerInput;
        private float previousTimeScale;
        private int closedAtFrame = -1;

        public bool IsOpen => overlay != null && overlay.activeSelf;
        public static bool HasActiveMenu => activeMenu != null;
        public static bool AnyOpen => HasActiveMenu && activeMenu.IsOpen;
        public static bool BlocksGameplayInput => HasActiveMenu && (activeMenu.IsOpen || activeMenu.closedAtFrame == Time.frameCount);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMenu() => activeMenu = null;

        private void Awake()
        {
            menuAction = KeyboardBindings.Action("Game/Pause");
            navigationHint = mainPanel.transform.Find("Content/Navigation Hint")?.GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            activeMenu = this;
            menuAction.performed += OnMenuPressed;
            KeyboardBindings.Changed += RefreshNavigationHint;
            RefreshNavigationHint();
            if (playerInput != null) playerInput.onActionTriggered += OnGameplayAction;
        }

        private void OnDisable()
        {
            if (playerInput != null) playerInput.onActionTriggered -= OnGameplayAction;
            menuAction.performed -= OnMenuPressed;
            KeyboardBindings.Changed -= RefreshNavigationHint;
            CloseOverlay();
            if (activeMenu == this) activeMenu = null;
        }

        private void OnMenuPressed(InputAction.CallbackContext context)
        {
            if (keyboardControls?.IsCapturing != true) Toggle();
        }

        private void RefreshNavigationHint()
        {
            if (navigationHint != null)
                navigationHint.text = $"{KeyboardBindings.Label("Game/Pause").ToUpperInvariant()} TO RESUME  /  ARROWS + ENTER TO SELECT";
        }

        private void OnGameplayAction(InputAction.CallbackContext context)
        {
            if (context.performed && context.action.name == "ResetLevel" && !BlocksGameplayInput)
                RestartLevel();
        }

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
            previousTimeScale = GameFeel.HitStopping ? GameFeel.ScaleBeforeHitStop : Time.timeScale;
            Time.timeScale = 0f;
            GameSfx.Play("ui.open");
            overlay.SetActive(true);
            mainPanel.SetActive(true);
            controlsPanel.SetActive(false);
            FitPanels();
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
            keyboardControls?.Cancel();
            GetComponent<GameBrightness>()?.Save();
            overlay.SetActive(false);
            GameSfx.Play("ui.close");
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
            GameSfx.Play("ui.confirm");
            keyboardControls ??= new KeyboardControlsPanel(controlsPanel.transform.Find("Content"), backButton, keycapSprite);
            mainPanel.SetActive(false);
            controlsPanel.SetActive(true);
            keyboardControls.Open();
        }

        public void ShowMain()
        {
            GameSfx.Play("ui.back");
            keyboardControls?.Cancel();
            controlsPanel.SetActive(false);
            mainPanel.SetActive(true);
            Select(controlsButton);
        }

        public void ToggleUnlimitedJumps()
        {
            PlatformerMotor.UnlimitedJumps = !PlatformerMotor.UnlimitedJumps;
            GameSfx.Play("ui.confirm");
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

        private void OnRectTransformDimensionsChange()
        {
            if (Application.isPlaying) FitPanels();
        }

        private void FitPanels()
        {
            var canvas = GetComponent<RectTransform>();
            if (canvas == null) return;
            Vector2 available = Vector2.Max(Vector2.one, canvas.rect.size - Vector2.one * 64f);
            FitPanel(mainPanel, available);
            FitPanel(controlsPanel, available);
        }

        private static void FitPanel(GameObject panel, Vector2 available)
        {
            if (panel == null || !panel.TryGetComponent<RectTransform>(out var rect)) return;
            float scale = Mathf.Min(1f, available.x / Mathf.Max(1f, rect.rect.width),
                available.y / Mathf.Max(1f, rect.rect.height));
            rect.localScale = Vector3.one * scale;
        }

        private static void Select(UnityEngine.UI.Button button)
        {
            if (EventSystem.current != null && button != null)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }
}
