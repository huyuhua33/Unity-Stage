using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    public sealed class ExhibitionTimer : MonoBehaviour
    {
        private const int SessionSeconds = 20 * 60;
        private static ExhibitionTimer instance;
        private double deadline;
        private int displayedSeconds = -1;
        private TMP_Text clock;
        private ExhibitionRoomHud rooms;
        private FirstBodyLesson bodyLesson;
        private CanvasGroup reminder;
        private double reminderStartedAt;
        private bool staffRequested, returning;
        private InputAction handoffAction;
        private InputAction restartClockAction;
        private InputAction easyModeAction;
        private GameObject easyModeBadge;
        private readonly EasyModeSupplies easySupplies = new();

        private bool CanHandOff => displayedSeconds == 0
            && !SimpleGameMenu.IsEnteringTextOrBinding;

        internal static void EnterScene(string path, TMP_FontAsset font, PlayerInput input)
        {
            if (instance == null)
            {
                var root = new GameObject("Exhibition Timer", typeof(RectTransform));
                DontDestroyOnLoad(root);
                instance = root.AddComponent<ExhibitionTimer>();
                instance.CreateDisplay(font);
            }
            bool playable = GameStages.IsGameScene(path) && path != GameStages.Path(GameStage.Intro);
            instance.bodyLesson.Bind(path, input);
            instance.rooms.EnterScene(path, playable ? input : null);
            instance.easySupplies.Bind(path, playable ? input : null);
            if (playable && instance.deadline == 0)
                instance.deadline = Time.realtimeSinceStartupAsDouble + SessionSeconds;
            if (!playable)
                instance.ResetSession();
            instance.easyModeBadge.SetActive(playable && EasyModeSupplies.Enabled);
            instance.clock.transform.parent.gameObject.SetActive(instance.deadline > 0);
            instance.Refresh();
        }

        private void ResetSession()
        {
            EasyModeSupplies.ResetMode();
            rooms.ResetSession();
            reminder.gameObject.SetActive(false);
            returning = staffRequested = false;
            deadline = 0;
            displayedSeconds = -1;
        }

        internal static bool TryDismissHint() => instance != null && instance.rooms.TryDismiss();

        private void OnEnable()
        {
            handoffAction = KeyboardBindings.Action("Game/ExhibitionHandoff");
            handoffAction.performed += OnHandoff;
            restartClockAction = KeyboardBindings.Action("Game/ExhibitionRestartClock");
            restartClockAction.performed += OnRestartClock;
            easyModeAction = KeyboardBindings.Action("Game/ToggleEasyMode");
            easyModeAction.performed += OnEasyMode;
        }

        private void OnDisable()
        {
            handoffAction.performed -= OnHandoff;
            restartClockAction.performed -= OnRestartClock;
            easyModeAction.performed -= OnEasyMode;
        }

        private void OnRestartClock(InputAction.CallbackContext context)
        {
            if (deadline <= 0 || returning || SceneFlowManager.IsLoading || SimpleGameMenu.IsEnteringTextOrBinding) return;
            deadline = Time.realtimeSinceStartupAsDouble + SessionSeconds;
            staffRequested = false;
            reminder.gameObject.SetActive(false);
            Refresh();
        }

        private void OnHandoff(InputAction.CallbackContext context)
        {
            if (CanHandOff) staffRequested = true;
        }

        private void OnEasyMode(InputAction.CallbackContext context)
        {
            if (deadline <= 0 || returning || SceneFlowManager.IsLoading || SimpleGameMenu.IsEnteringTextOrBinding) return;
            easySupplies.Toggle();
            easyModeBadge.SetActive(EasyModeSupplies.Enabled);
        }

        private void OnDestroy()
        {
            easySupplies.Dispose();
            rooms?.Dispose();
        }

        private void LateUpdate()
        {
            rooms.Refresh();
            easySupplies.Refresh();
        }

        private void Update()
        {
            if (deadline <= 0) return;
            Refresh();
            if (displayedSeconds != 0) return;
            if (reminder.gameObject.activeSelf)
            {
                float age = (float)(Time.realtimeSinceStartupAsDouble - reminderStartedAt);
                reminder.alpha = Mathf.SmoothStep(0f, 1f, age / 0.25f) *
                    (1f - Mathf.SmoothStep(0f, 1f, (age - 2.5f) / 0.75f));
                if (age >= 3.25f) reminder.gameObject.SetActive(false);
            }
            if (staffRequested && !returning && !SceneFlowManager.IsLoading)
            {
                returning = SceneFlowManager.RequestTitle();
                if (returning) Autopilot.Instance?.SetActive(false);
            }
        }

        private void Refresh()
        {
            if (deadline <= 0) return;
            int seconds = Math.Max(0, (int)Math.Ceiling(deadline - Time.realtimeSinceStartupAsDouble));
            if (seconds != displayedSeconds)
            {
                displayedSeconds = seconds;
                clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
                if (seconds == 0)
                {
                    reminderStartedAt = Time.realtimeSinceStartupAsDouble;
                    reminder.alpha = 0f;
                    reminder.gameObject.SetActive(true);
                }
            }
        }

        private void CreateDisplay(TMP_FontAsset font)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var badge = Panel("Countdown", new Color32(22, 23, 30, 225));
            badge.anchorMin = badge.anchorMax = badge.pivot = Vector2.one;
            badge.sizeDelta = new Vector2(158, 62);
            badge.anchoredPosition = new Vector2(-28, -24);
            clock = Caption(badge, font, 38);

            var roomBadge = Panel("Room Number", new Color32(22, 23, 30, 205));
            roomBadge.anchorMin = roomBadge.anchorMax = roomBadge.pivot = Vector2.one;
            roomBadge.sizeDelta = new Vector2(134, 62);
            roomBadge.anchoredPosition = new Vector2(-190, -24);
            var roomLabel = Caption(roomBadge, font, 34);

            var mode = Panel("Easy Mode", new Color32(22, 23, 30, 205));
            mode.anchorMin = mode.anchorMax = mode.pivot = Vector2.one;
            mode.sizeDelta = new Vector2(148, 62);
            mode.anchoredPosition = new Vector2(-328, -24);
            Caption(mode, font, 30).text = "簡單模式";
            easyModeBadge = mode.gameObject;
            easyModeBadge.SetActive(false);

            gameObject.AddComponent<GraphicRaycaster>();
            var lessonPanel = Panel("First Body Lesson", new Color32(22, 23, 30, 185));
            lessonPanel.anchorMin = lessonPanel.anchorMax = lessonPanel.pivot = new Vector2(0.5f, 0f);
            lessonPanel.sizeDelta = new Vector2(578, 48);
            lessonPanel.anchoredPosition = new Vector2(0f, 32f);
            bodyLesson = gameObject.AddComponent<FirstBodyLesson>();
            bodyLesson.SetCaption(Caption(lessonPanel, font, 27));
            var hint = Panel("Staff Hint", new Color32(24, 26, 35, 195));
            hint.anchorMin = hint.anchorMax = new Vector2(0.5f, 0.5f);
            hint.anchoredPosition = new Vector2(0, -76);
            hint.sizeDelta = new Vector2(450, 98);
            var button = hint.gameObject.AddComponent<Button>();
            button.targetGraphic = hint.GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            rooms = new ExhibitionRoomHud(roomLabel, button, Caption(hint, font, 30));

            var notice = Panel("Queue Reminder", new Color32(22, 23, 30, 175));
            notice.anchorMin = notice.anchorMax = notice.pivot = Vector2.one;
            notice.anchoredPosition = new Vector2(-28, -92);
            notice.sizeDelta = new Vector2(360, 48);
            Caption(notice, font, 24).text = "有人候位時，請換下一位";
            reminder = notice.gameObject.AddComponent<CanvasGroup>();
            reminder.blocksRaycasts = false;
            reminder.interactable = false;
            notice.gameObject.SetActive(false);
        }

        private RectTransform Panel(string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(transform, false);
            image.color = color;
            image.raycastTarget = false;
            return image.rectTransform;
        }

        private static TMP_Text Caption(RectTransform panel, TMP_FontAsset font, int size)
        {
            var label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(panel, false);
            Stretch(label.rectTransform);
            label.font = font;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
