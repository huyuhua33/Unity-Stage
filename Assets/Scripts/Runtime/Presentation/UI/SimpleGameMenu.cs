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
        [SerializeField] private TMP_Text reducedMotionLabel;
        [SerializeField] private Sprite keycapSprite;
        [SerializeField] private TMP_FontAsset guideFont;
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private UnityEvent restartInPlace = new();

        private static SimpleGameMenu activeMenu;
        [SerializeField] private LevelSelectionMap mapPrefab;
        private LevelSelectionMap selectionMap;
        private InputAction mapAction;
        private bool choosingStage;
        private GameObject previousSelection;
        private InputAction menuAction;
        private InputAction cancelAction;
        private KeyboardControlsPanel keyboardControls;
        private LeaderboardPanel leaderboard;
        private UnityEngine.UI.Button leaderboardButton;
        private UnityEngine.UI.Button unlimitedJumpsButton;
        private bool titleLeaderboardAvailable;
        private TMP_Text navigationHint;
        private bool restorePlayerInput;
        private float previousTimeScale;
        private int closedAtFrame = -1;

        public bool IsOpen => overlay != null && overlay.activeSelf;
        public static bool HasActiveMenu => activeMenu != null;
        internal static bool IsEnteringTextOrBinding => HasActiveMenu &&
            (activeMenu.keyboardControls?.IsCapturing == true || activeMenu.leaderboard?.IsTypingName == true);
        public static bool AnyOpen => HasActiveMenu && activeMenu.IsOpen;
        public static bool BlocksGameplayInput => HasActiveMenu && (activeMenu.choosingStage || activeMenu.IsOpen || activeMenu.leaderboard?.IsOpen == true
            || activeMenu.closedAtFrame == Time.frameCount);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMenu() => activeMenu = null;

        private void Awake()
        {
            mapAction = KeyboardBindings.Action("Game/LevelMap");
            menuAction = KeyboardBindings.Action("Game/Pause");
            cancelAction = KeyboardBindings.Action("Game/DialogueCancel");
            navigationHint = mainPanel.transform.Find("Content/Navigation Hint")?.GetComponent<TMP_Text>();
            unlimitedJumpsButton = unlimitedJumpsLabel?.GetComponentInParent<UnityEngine.UI.Button>(true);
            AddLeaderboardButton();
            ExhibitionTimer.EnterScene(gameObject.scene.path, guideFont, playerInput);
            if (playerInput != null && GameStages.TryGetStage(gameObject.scene.path, out var stage) && stage >= GameStage.Day1
                && playerInput.TryGetComponent<LevelProgressController>(out var progress))
                progress.gameObject.AddComponent<RoomPracticeControls>();
            if (playerInput != null && playerInput.TryGetComponent<Day3BodyController>(out var bodies))
                BodyRecallHint.Install(bodies, guideFont, keycapSprite);
        }

        private void OnEnable()
        {
            activeMenu = this;
            leaderboard?.SetTitleButtonVisible(titleLeaderboardAvailable);
            mapAction.performed += OnMapPressed;
            menuAction.performed += OnMenuPressed;
            cancelAction.performed += OnCancelPressed;
            ControlPrompts.Changed += RefreshNavigationHint;
            RefreshNavigationHint();
            if (playerInput != null) playerInput.onActionTriggered += OnGameplayAction;
        }

        private void OnDisable()
        {
            if (playerInput != null) playerInput.onActionTriggered -= OnGameplayAction;
            mapAction.performed -= OnMapPressed;
            EndMap();
            menuAction.performed -= OnMenuPressed;
            cancelAction.performed -= OnCancelPressed;
            ControlPrompts.Changed -= RefreshNavigationHint;
            leaderboard?.Dismiss();
            leaderboard?.SetTitleButtonVisible(false);
            CloseOverlay();
            if (activeMenu == this) activeMenu = null;
        }

        private void OnMapPressed(InputAction.CallbackContext context)
        {
            if (SceneFlowManager.IsLoading || keyboardControls?.IsCapturing == true
                || (context.control.device is Keyboard && leaderboard?.IsTypingName == true)) return;
            if (choosingStage) { selectionMap.Close(); return; }
            if (selectionMap == null)
            {
                selectionMap = FindFirstObjectByType<LevelSelectionMap>();
                if (selectionMap == null) selectionMap = Instantiate(mapPrefab);
            }
            selectionMap.OpenFrom(this);
        }

        internal void BeginMap(LevelSelectionMap map)
        {
            selectionMap = map;
            choosingStage = true;
            previousSelection = EventSystem.current?.currentSelectedGameObject;
            if (!IsOpen) PauseGameplay();
            GetComponent<Canvas>().enabled = false;
            GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = false;
        }

        internal void EndMap()
        {
            if (!choosingStage) return;
            choosingStage = false;
            closedAtFrame = Time.frameCount;
            GetComponent<Canvas>().enabled = true;
            GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = true;
            if (!IsOpen) ResumeGameplay();
            if (previousSelection != null && previousSelection.activeInHierarchy)
                EventSystem.current?.SetSelectedGameObject(previousSelection);
            previousSelection = null;
        }

        private void OnMenuPressed(InputAction.CallbackContext context)
        {
            if (ExhibitionTimer.TryDismissHint()) return;
            if (keyboardControls?.IsCapturing == true)
            {
                if (context.control.device is Gamepad) keyboardControls.Cancel();
                return;
            }
            if (choosingStage) selectionMap.Close();
            else Toggle();
        }

        private void OnCancelPressed(InputAction.CallbackContext context)
        {
            if ((choosingStage || IsOpen || leaderboard?.IsOpen == true) && context.control.device is Gamepad) OnMenuPressed(context);
        }

        private void RefreshNavigationHint()
        {
            if (navigationHint != null)
            {
                navigationHint.font = guideFont;
                navigationHint.text = ControlPrompts.UsingGamepad
                    ? $"十字鍵選擇　{ControlPrompts.Label("Game/DialogueAdvance")} 確認　{ControlPrompts.Label("Game/DialogueCancel")} 返回"
                    : $"方向鍵選擇　Enter 確認　{KeyboardBindings.Label("Game/Pause")} 返回";
            }
            RefreshJumpModeAccess();
            keyboardControls?.RefreshGamepadGuide();
        }

        private void RefreshJumpModeAccess()
        {
            bool visible = !ControlPrompts.UsingGamepad;
            if (unlimitedJumpsButton == null || unlimitedJumpsButton.gameObject.activeSelf == visible) return;

            var jumpNavigation = unlimitedJumpsButton.navigation;
            var above = jumpNavigation.selectOnUp;
            var below = jumpNavigation.selectOnDown;
            if (above != null)
            {
                var navigation = above.navigation;
                navigation.selectOnDown = visible ? unlimitedJumpsButton : below;
                above.navigation = navigation;
            }
            if (below != null)
            {
                var navigation = below.navigation;
                navigation.selectOnUp = visible ? unlimitedJumpsButton : above;
                below.navigation = navigation;
            }
            var events = EventSystem.current;
            if (!visible && events != null && events.currentSelectedGameObject == unlimitedJumpsButton.gameObject)
                events.SetSelectedGameObject((below ?? above ?? continueButton).gameObject);
            unlimitedJumpsButton.gameObject.SetActive(visible);
        }

        private void OnGameplayAction(InputAction.CallbackContext context)
        {
            if (context.performed && context.action.name == "ResetLevel" && !BlocksGameplayInput)
                RestartLevel();
        }

        public void Toggle()
        {
            if (SceneFlowManager.IsLoading) return;
            if (leaderboard?.IsOpen == true)
            {
                leaderboard.Back();
                return;
            }
            if (!IsOpen) Open();
            else if (controlsPanel.activeSelf) ShowMain();
            else Close();
        }

        public void Open()
        {
            if (IsOpen || overlay == null || SceneFlowManager.IsLoading || leaderboard?.IsOpen == true) return;
            PauseGameplay();
            leaderboard?.SetTitleButtonVisible(false);
            GameSfx.Play("ui.open");
            overlay.SetActive(true);
            mainPanel.SetActive(true);
            controlsPanel.SetActive(false);
            FitPanels();
            RefreshJumpModeLabel();
            RefreshMotionLabel();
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
            ResumeGameplay();
            if (isActiveAndEnabled) leaderboard?.SetTitleButtonVisible(titleLeaderboardAvailable);
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null
                && events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
        }

        private void PauseGameplay()
        {
            restorePlayerInput = playerInput != null && playerInput.inputIsActive;
            if (restorePlayerInput) playerInput.DeactivateInput();
            previousTimeScale = GameFeel.HitStopping ? GameFeel.ScaleBeforeHitStop : Time.timeScale;
            Time.timeScale = 0f;
            LeaderboardRun.SetPaused(true);
        }

        private void ResumeGameplay()
        {
            Time.timeScale = previousTimeScale;
            LeaderboardRun.SetPaused(false);
            if (restorePlayerInput && playerInput != null) playerInput.ActivateInput();
            restorePlayerInput = false;
        }

        public void ShowControls()
        {
            GameSfx.Play("ui.confirm");
            keyboardControls ??= new KeyboardControlsPanel(controlsPanel.transform.Find("Content"), backButton, keycapSprite, guideFont);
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

        public void ToggleReducedMotion()
        {
            GameFeel.SetReducedMotion(!GameFeel.ReducedMotion);
            GameSfx.Play("ui.confirm");
            RefreshMotionLabel();
        }

        private void RefreshMotionLabel()
        {
            if (reducedMotionLabel != null)
                reducedMotionLabel.text = GameFeel.ReducedMotion ? "減少晃動　開" : "減少晃動　關";
        }

        internal static void RestoreSlowMotion(float slowScale, float normalScale)
        {
            if (HasActiveMenu && (AnyOpen || activeMenu.choosingStage) && activeMenu.previousTimeScale == slowScale) activeMenu.previousTimeScale = normalScale;
            else if (Time.timeScale == slowScale) Time.timeScale = normalScale;
        }

        public void ToggleUnlimitedJumps()
        {
            if (ControlPrompts.UsingGamepad) return;
            PlatformerMotor.UnlimitedJumps = !PlatformerMotor.UnlimitedJumps;
            if (PlatformerMotor.UnlimitedJumps) LeaderboardRun.Invalidate();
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
                SceneFlowManager.ReloadScene(gameObject.scene.path);
            }
        }

        private void RefreshJumpModeLabel()
        {
            if (unlimitedJumpsLabel != null)
                unlimitedJumpsLabel.text = PlatformerMotor.UnlimitedJumps ? "無限跳躍（作弊）　開" : "無限跳躍（作弊）　關";
        }

        private void OnRectTransformDimensionsChange()
        {
            if (Application.isPlaying) FitPanels();
        }

        private void LateUpdate()
        {
            if (!choosingStage) leaderboard?.Tick();
        }

        private void FitPanels()
        {
            var canvas = GetComponent<RectTransform>();
            if (canvas == null) return;
            Vector2 available = Vector2.Max(Vector2.one, canvas.rect.size - Vector2.one * 64f);
            FitPanel(mainPanel, available);
            FitPanel(controlsPanel, available);
            leaderboard?.Fit(available);
        }

        private LeaderboardPanel Board => leaderboard ??= new LeaderboardPanel((RectTransform)transform, guideFont, controlsButton.colors);

        private void AddLeaderboardButton()
        {
            var parent = controlsButton.transform.parent;
            var previousNavigation = controlsButton.navigation;
            leaderboardButton = Board.AddMenuButton(parent, OpenLeaderboard);
            leaderboardButton.transform.SetSiblingIndex(controlsButton.transform.GetSiblingIndex() + 1);
            var layout = leaderboardButton.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            var sourceLayout = controlsButton.GetComponent<UnityEngine.UI.LayoutElement>();
            layout.minHeight = sourceLayout.minHeight;
            layout.preferredHeight = sourceLayout.preferredHeight;
            leaderboardButton.navigation = previousNavigation;
            var nav = leaderboardButton.navigation;
            nav.selectOnUp = controlsButton;
            leaderboardButton.navigation = nav;
            if (nav.selectOnDown != null)
            {
                var below = nav.selectOnDown.navigation;
                below.selectOnUp = leaderboardButton;
                nav.selectOnDown.navigation = below;
            }
            previousNavigation.selectOnDown = leaderboardButton;
            controlsButton.navigation = previousNavigation;
            var panel = (RectTransform)mainPanel.transform;
            var content = parent.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            panel.sizeDelta += Vector2.up * (layout.preferredHeight + content.spacing);
        }

        private void OpenLeaderboard()
        {
            if (SceneFlowManager.IsLoading || Board.IsOpen) return;
            GameSfx.Play("ui.open");
            Board.SetTitleButtonVisible(false);
            Board.Open(LeaderboardRun.Finished, () =>
            {
                closedAtFrame = Time.frameCount;
                if (IsOpen) Select(leaderboardButton);
                else Board.SetTitleButtonVisible(titleLeaderboardAvailable);
            });
            FitPanels();
        }

        internal static void SetTitleLeaderboardAvailable(bool available)
        {
            if (!HasActiveMenu) return;
            activeMenu.titleLeaderboardAvailable = available;
            if (available) activeMenu.Board.AddTitleButton(activeMenu.OpenLeaderboard);
            activeMenu.Board.SetTitleButtonVisible(available && !activeMenu.IsOpen);
        }

        internal static bool IsTitleLeaderboardPosition(Vector2 point) => HasActiveMenu
            && activeMenu.leaderboard?.IsTitleButtonPosition(point) == true;

        internal static bool ShowResults(LeaderboardRun.Result result, System.Action returnToTitle, System.Action continueToDay5 = null)
        {
            if (!HasActiveMenu) return false;
            var menu = activeMenu;
            if (menu.playerInput != null) menu.playerInput.DeactivateInput();
            menu.Board.OpenFinish(result, continueToDay5, returnToTitle);
            menu.FitPanels();
            return true;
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
