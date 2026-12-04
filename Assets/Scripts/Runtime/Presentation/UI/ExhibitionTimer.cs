using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    public sealed class ExhibitionTimer : MonoBehaviour
    {
        private const int SessionSeconds = 15 * 60;
        private static ExhibitionTimer instance;
        private double deadline;
        private int displayedSeconds = -1;
        private TMP_Text clock;
        private ExhibitionRoomHud rooms;
        private GameObject timeUp;
        private PlayerInput player;
        private bool staffRequested, returning;
        public static bool Expired => instance != null && instance.timeUp.activeSelf;

        internal static void EnterScene(string path, TMP_FontAsset font, PlayerInput input)
        {
            if (instance == null)
            {
                var root = new GameObject("Exhibition Timer", typeof(RectTransform));
                DontDestroyOnLoad(root);
                instance = root.AddComponent<ExhibitionTimer>();
                instance.CreateDisplay(font);
            }
            instance.player = input;
            bool playable = GameStages.IsGameScene(path) && path != GameStages.Path(GameStage.Intro);
            instance.rooms.EnterScene(path, playable ? input : null);
            if (playable && instance.deadline == 0)
                instance.deadline = Time.realtimeSinceStartupAsDouble + SessionSeconds;
            if (!playable && (instance.returning || !instance.IsDue))
                instance.ResetSession();
            instance.clock.transform.parent.gameObject.SetActive(instance.deadline > 0);
            instance.Refresh();
        }

        private bool IsDue => deadline > 0 && Time.realtimeSinceStartupAsDouble >= deadline;

        private void ResetSession()
        {
            rooms.ResetSession();
            if (timeUp.activeSelf) Time.timeScale = 1f;
            timeUp.SetActive(false);
            returning = staffRequested = false;
            deadline = 0;
            displayedSeconds = -1;
        }

        internal static bool TryDismissHint() => instance != null && instance.rooms.TryDismiss();

        private void OnDestroy() => rooms?.Dispose();

        private void LateUpdate() => rooms.Refresh();

        private void Update()
        {
            if (deadline <= 0) return;
            Refresh();
            if (!timeUp.activeSelf) return;
            Time.timeScale = 0f;
            if (player != null && player.inputIsActive) player.DeactivateInput();
            if (EventSystem.current != null) EventSystem.current.enabled = false;
            if (Keyboard.current?.f10Key.wasPressedThisFrame == true) staffRequested = true;
            if (staffRequested && !returning && !SceneFlowManager.IsLoading)
                returning = SceneFlowManager.RequestTitle();
        }

        private void Refresh()
        {
            if (deadline <= 0) return;
            int seconds = Math.Max(0, (int)Math.Ceiling(deadline - Time.realtimeSinceStartupAsDouble));
            if (seconds != displayedSeconds)
            {
                displayedSeconds = seconds;
                clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }
            if (seconds == 0 && !timeUp.activeSelf)
            {
                timeUp.SetActive(true);
                LeaderboardRun.Invalidate();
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

            gameObject.AddComponent<GraphicRaycaster>();
            var hint = Panel("Staff Hint", new Color32(24, 26, 35, 195));
            hint.anchorMin = hint.anchorMax = new Vector2(0.5f, 0.5f);
            hint.anchoredPosition = new Vector2(0, -76);
            hint.sizeDelta = new Vector2(450, 98);
            var button = hint.gameObject.AddComponent<Button>();
            button.targetGraphic = hint.GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            rooms = new ExhibitionRoomHud(roomLabel, button, Caption(hint, font, 30));

            var overlay = Panel("Time Up", new Color32(17, 18, 24, 249));
            Stretch(overlay);
            Caption(overlay, font, 64).text = "<size=65%>本次試玩時間已到</size>\n請換下一位玩家\n<size=45%>工作人員請按 F10 回到標題畫面</size>";
            timeUp = overlay.gameObject;
            timeUp.SetActive(false);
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
