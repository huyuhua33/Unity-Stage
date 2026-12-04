using System;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    internal sealed class LeaderboardPanel
    {
        private const int VisibleRows = 8;
        private static readonly Color Ink = new Color32(20, 24, 38, 255);
        private static readonly Color Gold = new Color32(238, 198, 127, 255);
        private static readonly Color Paper = new Color32(249, 240, 222, 255);
        private static readonly Color Muted = new Color32(167, 179, 203, 255);
        private static readonly Regex InvalidName = new(@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]");
        private static readonly Vector2 PanelSize = new(1080, 822);
        private static readonly string[] StageLabels = { "第一天", "第二天", "第三天", "第四天", "第五天", "總時數" };
        private const int TotalIndex = 5;

        private readonly RectTransform canvas;
        private readonly TMP_FontAsset font;
        private readonly ColorBlock colors;
        private readonly TMP_Text[] names = new TMP_Text[VisibleRows];
        private readonly TMP_Text[] times = new TMP_Text[VisibleRows];
        private readonly Button[] stageTabs = new Button[StageLabels.Length];
        private Button titleButton, saveButton, refreshButton, backButton, metroButton;
        private Button exhibitionTab, stagesTab;
        private RectTransform root, panel;
        private TMP_Text heading, round, boardMessage, personalTime, note, backLabel;
        private TMP_InputField nameInput;
        private LeaderboardClient client;
        private LeaderboardRun.Result score;
        private Action close, continueToMetro;
        private bool finishMode, reading, refreshAgain, pending;
        private bool showingExhibition;
        private int stageIndex;
        private int generation, shownRows;
        private float nextRefreshAt;

        public LeaderboardPanel(RectTransform canvas, TMP_FontAsset font, ColorBlock colors)
        {
            this.canvas = canvas;
            this.font = font;
            this.colors = colors;
        }

        public bool IsTypingName => IsOpen && nameInput.isFocused;
        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public Button AddMenuButton(Transform parent, Action open) =>
            MakeButton(NewRect("Leaderboard Button", parent), "排行榜", open, out _);

        public void AddTitleButton(Action open)
        {
            if (titleButton != null) return;
            var rect = NewRect("Open Leaderboard", canvas);
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(453, 49);
            rect.sizeDelta = new Vector2(216, 76);
            titleButton = MakeButton(rect, "排行榜", open, out _);
            titleButton.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        public void SetTitleButtonVisible(bool visible)
        {
            if (titleButton != null) titleButton.gameObject.SetActive(visible && !IsOpen);
        }

        public bool IsTitleButtonPosition(Vector2 point) => titleButton != null && titleButton.gameObject.activeInHierarchy
            && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)titleButton.transform, point);

        public void Open(LeaderboardRun.Result result, Action onClose) => Show(result, onClose, null, false);

        public void OpenFinish(LeaderboardRun.Result result, Action next, Action title) => Show(result, title, next, true);

        private string CurrentBoard => showingExhibition ? LeaderboardRun.Exhibition
            : stageIndex == TotalIndex ? LeaderboardRun.Total : LeaderboardRun.BoardFor(GameStage.Day1 + stageIndex);

        private void Show(LeaderboardRun.Result result, Action onClose, Action next, bool completingStage)
        {
            if (root == null) Build();
            if (IsOpen) Dismiss();
            score = result;
            close = onClose;
            continueToMetro = next;
            finishMode = completingStage;
            pending = false;
            client = LeaderboardClient.Instance;
            client.Changed += OnSyncChanged;
            stageIndex = result?.SingleStage is GameStage stage ? (int)stage - (int)GameStage.Day1 : TotalIndex;
            showingExhibition = result == null || (result.SingleStage == null && (result.LoadingRound || result.Round != null));
            heading.text = finishMode ? (result?.SingleStage != null ? StageLabels[stageIndex] : "第四天") + "通關" : "排行榜";
            backLabel.text = finishMode ? "回標題" : "返回";
            metroButton.gameObject.SetActive(next != null);
            nameInput.SetTextWithoutNotify("");
            root.gameObject.SetActive(true);
            RenderScore();
            Select(PreferredButton);
            ShowBoard(client.CachedBoard(CurrentBoard));
            ReadBoard();
        }

        private Button PreferredButton => continueToMetro != null ? metroButton : backButton;

        public void Back()
        {
            if (!IsOpen || nameInput.isFocused) return;
            if (finishMode) return;
            Return();
        }

        public void Dismiss()
        {
            if (!IsOpen) return;
            generation++;
            reading = refreshAgain = false;
            client.Changed -= OnSyncChanged;
            nameInput.DeactivateInputField();
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null
                && events.currentSelectedGameObject.transform.IsChildOf(root))
                events.SetSelectedGameObject(null);
            root.gameObject.SetActive(false);
        }

        public void Fit(Vector2 available)
        {
            if (panel != null)
                panel.localScale = Vector3.one * Mathf.Min(1f, available.x / PanelSize.x, available.y / PanelSize.y);
        }

        public void Tick()
        {
            if (!IsOpen || SceneFlowManager.IsLoading) return;
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == null)
                Select(PreferredButton);
            if (client.IsConfigured && !reading && Time.unscaledTime >= nextRefreshAt) ReadBoard();
        }

        private void Return()
        {
            GameSfx.Play("ui.back");
            if (!finishMode) Dismiss();
            close?.Invoke();
        }

        private void ContinueToMetro()
        {
            GameSfx.Play("ui.confirm");
            continueToMetro?.Invoke();
            if (SceneFlowManager.IsLoading) Dismiss();
        }

        private void ReadBoard()
        {
            if (reading)
            {
                refreshAgain = true;
                return;
            }
            reading = true;
            boardMessage.text = "更新排行榜中…";
            int requestGeneration = generation;
            client.FetchBoard(CurrentBoard, response =>
            {
                if (requestGeneration != generation) return;
                reading = false;
                nextRefreshAt = Time.unscaledTime + 15f;
                if (response.ok)
                {
                    ShowBoard(response);
                    boardMessage.text = shownRows == 0 ? (showingExhibition ? "這一輪還沒有成績" : "這個榜還沒有成績") : "";
                }
                else if (response.error == "unconfigured")
                    boardMessage.text = "這台電腦尚未設定共用排行榜";
                else if (response.error == "version")
                    boardMessage.text = "排行榜服務尚未更新";
                else boardMessage.text = shownRows == 0 ? "暫時無法讀取排行榜。請再更新一次。" : "暫時無法更新。畫面顯示上次讀取的成績。";

                if (!refreshAgain) return;
                refreshAgain = false;
                ReadBoard();
            });
        }

        private void ShowBoard(LeaderboardClient.Response data)
        {
            round.text = showingExhibition ? data?.roundName ?? ""
                : stageIndex == TotalIndex ? "第一天～第四天" : StageLabels[stageIndex];
            UpdateRows(data?.entries);
        }

        private void SelectBoard(bool exhibition, int index)
        {
            if (showingExhibition == exhibition && stageIndex == index) return;
            GameSfx.Play("ui.confirm");
            showingExhibition = exhibition;
            stageIndex = index;
            generation++;
            reading = refreshAgain = false;
            RenderScore();
            ShowBoard(client.CachedBoard(CurrentBoard));
            ReadBoard();
        }

        private void UpdateRows(LeaderboardClient.Entry[] entries)
        {
            shownRows = Mathf.Min(VisibleRows, entries?.Length ?? 0);
            for (int i = 0; i < VisibleRows; i++)
            {
                names[i].text = i < shownRows ? entries[i].name : "—";
                times[i].text = i < shownRows ? LeaderboardRun.Format(entries[i].milliseconds) : "—";
            }
        }

        private void OnSyncChanged()
        {
            bool wasPending = pending;
            RenderScore();
            if (wasPending && !pending) ReadBoard();
        }

        private void RenderScore()
        {
            pending = score?.RegisteredName != null && client.IsPending(score.Id);
            bool canRegister = CanRegister;
            bool wasEntering = nameInput.gameObject.activeSelf;
            nameInput.gameObject.SetActive(canRegister);
            saveButton.gameObject.SetActive(canRegister);
            if (wasEntering && !canRegister) Select(PreferredButton);
            personalTime.text = score == null ? (finishMode ? "練習通關" : "") : $"你的通關時間　{LeaderboardRun.Format(score.Milliseconds)}";
            if (score?.RegisteredName != null)
                note.text = pending ? $"已在本機保存，等待同步至{ScoreDestination}。" : $"已登記至{ScoreDestination}。";
            else if (canRegister)
                note.text = $"自願登記至{ScoreDestination}。暱稱與時間會公開顯示。";
            else if (score == null)
                note.text = !showingExhibition && stageIndex != TotalIndex
                    ? "從選關地圖進入這一關，抵達出口即可登記。"
                    : "從標題開始第一天，抵達第四天工廠出口即可登記。";
            else if (score.LoadingRound)
                note.text = "正在確認這趟遊玩的輪次…";
            else
                note.text = "這台電腦尚未設定共用排行榜。";
            RefreshTabs();
            WireNavigation(canRegister);
        }

        private bool CanRegister => score != null && !score.LoadingRound && score.RegisteredName == null && client.IsConfigured;

        private string ScoreDestination => score.SingleStage is GameStage stage
            ? StageLabels[(int)stage - (int)GameStage.Day1] + "榜"
            : score.Round != null ? $"「{score.RoundName}」與總時數榜" : "總時數榜";

        private void Submit()
        {
            if (!CanRegister) return;
            string nickname = nameInput.text.Trim();
            if (nickname.Length == 0 || nickname.Length > 20 || InvalidName.IsMatch(nickname))
            {
                note.text = "請輸入 1 到 20 個字元的暱稱。";
                nameInput.Select();
                nameInput.ActivateInputField();
                return;
            }
            GameSfx.Play("ui.confirm");
            client.Queue(score, nickname);
        }

        private void WireNavigation(bool canRegister)
        {
            var metro = continueToMetro != null ? metroButton : null;
            var activeTab = showingExhibition ? exhibitionTab : stageTabs[stageIndex];
            SetNavigation(refreshButton, null, backButton, canRegister ? nameInput : activeTab);
            SetNavigation(backButton, refreshButton, metro, canRegister ? nameInput : activeTab);
            SetNavigation(metroButton, backButton, null, canRegister ? saveButton : activeTab);
            SetNavigation(nameInput, null, saveButton, activeTab, refreshButton);
            SetNavigation(saveButton, nameInput, null, activeTab, PreferredButton);

            Selectable rowBelow = canRegister ? nameInput : backButton;
            SetNavigation(exhibitionTab, null, stagesTab, down: rowBelow);
            SetNavigation(stagesTab, exhibitionTab, showingExhibition ? null : stageTabs[0], down: rowBelow);
            for (int i = 0; i < stageTabs.Length; i++)
                SetNavigation(stageTabs[i], i == 0 ? stagesTab : stageTabs[i - 1],
                    i + 1 < stageTabs.Length ? stageTabs[i + 1] : null, down: rowBelow);
        }

        private void RefreshTabs()
        {
            MarkTab(exhibitionTab, showingExhibition);
            MarkTab(stagesTab, !showingExhibition);
            for (int i = 0; i < stageTabs.Length; i++)
            {
                stageTabs[i].gameObject.SetActive(!showingExhibition);
                MarkTab(stageTabs[i], i == stageIndex);
            }
        }

        private void MarkTab(Button tab, bool selected)
        {
            var palette = colors;
            if (selected) palette.normalColor = colors.selectedColor;
            tab.colors = palette;
            tab.GetComponentInChildren<TMP_Text>(true).color = selected ? Gold : Paper;
        }

        private void Build()
        {
            root = NewRect("Leaderboard View", canvas);
            Stretch(root);
            root.gameObject.AddComponent<Image>().color = new Color32(5, 8, 15, 208);
            panel = NewRect("Leaderboard Card", root);
            panel.sizeDelta = PanelSize;
            panel.gameObject.AddComponent<Image>().color = Ink;
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(156, 127, 81, 255);
            outline.effectDistance = new Vector2(2, -2);

            heading = Text(Place(panel, "Heading", 55, 33, 650, 58), "", 52, Paper);
            round = Text(Place(panel, "Current Round", 708, 45, 317, 45), "", 28, Gold, TextAlignmentOptions.MidlineRight);
            Line(55, 112, 970);
            exhibitionTab = MakeButton(Place(panel, "Exhibition Tab", 55, 125, 120, 42),
                "展場", () => SelectBoard(true, stageIndex), out _);
            stagesTab = MakeButton(Place(panel, "Stages Tab", 185, 125, 120, 42),
                "關卡", () => SelectBoard(false, stageIndex), out _);
            for (int i = 0; i < stageTabs.Length; i++)
            {
                int index = i;
                stageTabs[i] = MakeButton(Place(panel, i == TotalIndex ? "Total Tab" : $"Day {i + 1} Tab",
                    339 + i * 115, 125, 111, 42), StageLabels[i], () => SelectBoard(false, index), out var tabLabel);
                tabLabel.fontSize = 24;
            }
            Text(Place(panel, "Rank Header", 70, 172, 85, 35), "名次", 23, Muted);
            Text(Place(panel, "Name Header", 165, 172, 500, 35), "暱稱", 23, Muted);
            Text(Place(panel, "Time Header", 780, 172, 216, 35), "通關時間", 23, Muted, TextAlignmentOptions.MidlineRight);
            for (int i = 0; i < VisibleRows; i++)
            {
                var row = Place(panel, "Score " + (i + 1), 55, 208 + i * 40, 970, 36);
                var stripe = row.gameObject.AddComponent<Image>();
                stripe.color = i % 2 == 0 ? new Color32(33, 40, 59, 255) : new Color32(27, 33, 50, 255);
                stripe.raycastTarget = false;
                Color color = i == 0 ? Gold : Paper;
                Text(Place(row, "Rank", 17, 0, 75, 36), (i + 1).ToString("00"), 26, color);
                names[i] = Text(Place(row, "Nickname", 110, 0, 635, 36), "", 27, color);
                times[i] = Text(Place(row, "Time", 724, 0, 217, 36), "", 28, color, TextAlignmentOptions.MidlineRight);
            }

            boardMessage = Text(Place(panel, "Board Status", 55, 529, 970, 37), "", 24, Muted);
            Line(55, 572, 970);
            personalTime = Text(Place(panel, "Personal Time", 55, 583, 970, 41), "", 34, Gold);
            nameInput = MakeInput(Place(panel, "Nickname Input", 55, 632, 704, 56));
            saveButton = MakeButton(Place(panel, "Submit Score", 775, 632, 250, 56), "登記成績", Submit, out _);
            note = Text(Place(panel, "Score Status", 55, 695, 970, 34), "", 23, Muted);

            refreshButton = MakeButton(Place(panel, "Refresh", 55, 744, 200, 54), "更新排行榜", ReadBoard, out _);
            backButton = MakeButton(Place(panel, "Back", 542, 744, 205, 54), "返回", Return, out backLabel);
            metroButton = MakeButton(Place(panel, "Play Day 5", 765, 744, 260, 54), "繼續玩第五天", ContinueToMetro, out _);
            root.gameObject.SetActive(false);
        }

        private TMP_InputField MakeInput(RectTransform rect)
        {
            var background = rect.gameObject.AddComponent<Image>();
            background.color = new Color32(42, 49, 68, 255);
            var viewport = NewRect("Text Area", rect);
            Stretch(viewport, new Vector2(16, 5), new Vector2(-16, -5));
            viewport.gameObject.AddComponent<RectMask2D>();
            var value = Text(NewRect("Text", viewport), "", 28, Paper);
            value.overflowMode = TextOverflowModes.Overflow;
            var placeholder = Text(NewRect("Placeholder", viewport), "輸入暱稱", 28, Muted);
            Stretch(value.rectTransform);
            Stretch(placeholder.rectTransform);
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = background;
            input.textViewport = viewport;
            input.textComponent = value;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = 20;
            input.richText = false;
            return input;
        }

        private Button MakeButton(RectTransform rect, string caption, Action click, out TMP_Text label)
        {
            var image = rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = colors;
            label = Text(NewRect("Label", rect), caption, 28, Paper, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            button.onClick.AddListener(() => click());
            return button;
        }

        private TMP_Text Text(RectTransform rect, string value, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.richText = false;
            label.text = value;
            return label;
        }

        private void Line(int x, int y, int width)
        {
            var line = Place(panel, "Divider", x, y, width, 1).gameObject.AddComponent<Image>();
            line.color = new Color32(108, 96, 86, 255);
            line.raycastTarget = false;
        }

        private static void SetNavigation(Selectable item, Selectable left, Selectable right,
            Selectable up = null, Selectable down = null)
        {
            item.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = right,
                selectOnUp = up, selectOnDown = down
            };
        }

        private static void Select(Selectable item) => EventSystem.current?.SetSelectedGameObject(item.gameObject);

        private static RectTransform NewRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Place(Transform parent, string name, int x, int y, int width, int height)
        {
            var rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void Stretch(RectTransform rect, Vector2 min = default, Vector2 max = default)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = min;
            rect.offsetMax = max;
        }
    }
}
