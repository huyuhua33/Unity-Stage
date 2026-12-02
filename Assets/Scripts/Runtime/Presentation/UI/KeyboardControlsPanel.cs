using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace OverMyDeadBody
{
    internal sealed class KeyboardControlsPanel
    {
        private static readonly string[] PageTitles = { "移動", "動作", "劇情與選單", "手把" };
        private static readonly Color Ink = new(0.13f, 0.09f, 0.19f);
        private static readonly Color Paper = new(0.98f, 0.93f, 0.85f);
        private static readonly Color Accent = new(1f, 0.79f, 0.47f);
        private static readonly Color ButtonColor = new(0.26f, 0.19f, 0.34f);
        private const string Instructions = "選擇鍵帽來更改按鍵。";

        private readonly Transform content;
        private readonly Sprite keycapSprite;
        private readonly TMP_FontAsset font;
        private readonly TMP_Text status;
        private readonly TMP_Text gamepadGuide;
        private readonly UnityEngine.UI.Button reset;
        private readonly UnityEngine.UI.Button[] tabs;
        private readonly GameObject[] pages;
        private readonly List<(InputAction action, int index, TMP_Text glyph)> glyphs = new();
        private InputActionRebindingExtensions.RebindingOperation capture;
        private EventSystem captureEvents;
        private bool restoreNavigation;

        internal bool IsCapturing => capture != null;

        internal KeyboardControlsPanel(Transform content, UnityEngine.UI.Button back, Sprite keycapSprite, TMP_FontAsset guideFont)
        {
            this.content = content;
            this.keycapSprite = keycapSprite;
            var title = content.Find("Title").GetComponent<TMP_Text>();
            font = guideFont != null ? guideFont : title.font;
            title.font = font;
            title.text = "操作設定";
            content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = 8f;
            foreach (Transform item in content)
                if (item != title.transform && item != back.transform) item.gameObject.SetActive(false);

            var tabBar = Horizontal("Tabs", content, 44f);
            tabs = new UnityEngine.UI.Button[PageTitles.Length];
            pages = new GameObject[PageTitles.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                int page = i;
                tabs[i] = TextButton(PageTitles[i], tabBar, () => ShowPage(page));
                tabs[i].GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1f;
                if (i < KeyboardBindings.Pages.Length) pages[i] = BuildPage(KeyboardBindings.Pages[i]);
            }

            tabs[^1].GetComponentInChildren<TMP_Text>().font = guideFont;
            gamepadGuide = Text("手把操作", content, 32f, TextAlignmentOptions.MidlineLeft);
            gamepadGuide.font = guideFont;
            gamepadGuide.richText = true;
            gamepadGuide.lineSpacing = 5f;
            gamepadGuide.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 404f;
            pages[^1] = gamepadGuide.gameObject;
            status = Text("Binding status", content, 19f, TextAlignmentOptions.Center);
            status.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 36f;
            status.color = Accent;
            var footer = Horizontal("Controls footer", content, 48f);
            reset = TextButton("還原預設按鍵", footer, () =>
            {
                Cancel();
                KeyboardBindings.RestoreDefaults();
                RefreshGlyphs();
                status.text = "已還原預設按鍵。";
            });
            reset.GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1f;
            back.transform.SetParent(footer, false);
            back.GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1f;
        }

        internal void Open()
        {
            RefreshGlyphs();
            ShowPage(ControlPrompts.UsingGamepad ? pages.Length - 1 : 0);
        }

        internal void RefreshGamepadGuide()
        {
            if (!gamepadGuide.isActiveAndEnabled) return;
            string Keys(string path) => ControlPrompts.GamepadLabel(path, includeAlternates: true);
            gamepadGuide.text = $"<line-height=124%>移動／拋射瞄準<pos=44%>左搖桿／十字鍵\n"
                + $"跳躍<pos=44%>{Keys("Player/Jump")}\n"
                + $"喝酒<pos=44%>{Keys("Player/Drink")}\n"
                + $"放屁<pos=44%>{Keys("Player/Sober")}\n"
                + $"留下／收回身體<pos=44%>{Keys("Player/Shadow")}\n"
                + $"回到存檔點<pos=44%>{Keys("Player/Restart")}\n"
                + $"和角色對話<pos=44%>{Keys("Game/NarrativeInteract")}\n"
                + $"繼續／跳過對話<pos=44%>{Keys("Game/DialogueAdvance")} ／ {Keys("Game/DialogueCancel")}\n"
                + $"標題畫面選關<pos=44%>{Keys("Game/LevelMap")}\n"
                + $"暫停／繼續<pos=44%>{Keys("Game/Pause")}</line-height>";
        }

        internal void Cancel() => capture?.Cancel();

        private GameObject BuildPage(KeyboardBindings.Row[] rows)
        {
            var container = Node("Binding page", content);
            container.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 404f;
            var list = container.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            list.childControlWidth = list.childControlHeight = list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;
            list.spacing = 2f;
            foreach (var row in rows)
            {
                var action = KeyboardBindings.Action(row.ActionPath);
                var line = Horizontal(row.Label, container, 56f);
                var label = Text("Action", line, 26f, TextAlignmentOptions.MidlineLeft);
                label.text = row.Label;
                label.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1f;
                foreach (int index in KeyboardBindings.Slots(action, row.Part))
                    AddKeycap(line, action, index, row.Label);
            }
            return container.gameObject;
        }

        private void AddKeycap(Transform parent, InputAction action, int index, string label)
        {
            var root = Node("Key binding", parent);
            root.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredWidth = 82f;
            var image = root.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = keycapSprite;
            image.color = Paper;
            var button = root.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            Style(button, Paper);
            var glyph = Text("Key", root, 22f, TextAlignmentOptions.Center);
            Stretch(glyph.rectTransform, new Vector2(12, 19), new Vector2(-12, -8));
            glyph.enableAutoSizing = true;
            glyph.fontSizeMin = 12f;
            glyph.fontSizeMax = 22f;
            glyph.textWrappingMode = TextWrappingModes.NoWrap;
            glyph.color = Ink;
            glyphs.Add((action, index, glyph));
            button.onClick.AddListener(() => BeginCapture(action, index, label));
        }

        private void ShowPage(int selected)
        {
            Cancel();
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].SetActive(i == selected);
                Style(tabs[i], i == selected ? new Color(0.44f, 0.30f, 0.37f) : ButtonColor);
            }
            bool isGuide = selected == pages.Length - 1;
            reset.gameObject.SetActive(!isGuide);
            status.text = isGuide ? "" : Instructions;
            RefreshGamepadGuide();
            EventSystem.current?.SetSelectedGameObject(tabs[selected].gameObject);
        }

        private void RefreshGlyphs()
        {
            foreach (var (action, index, glyph) in glyphs)
                glyph.text = action.GetBindingDisplayString(index);
        }

        private void BeginCapture(InputAction action, int index, string label)
        {
            Cancel();
            status.text = $"按下「{label}」的新按鍵，Esc 取消";
            captureEvents = EventSystem.current;
            restoreNavigation = captureEvents != null && captureEvents.sendNavigationEvents;
            if (captureEvents != null) captureEvents.sendNavigationEvents = false;
            // Capture separately so existing bindings are only changed after conflict validation.
            string result = "";
            capture = new InputActionRebindingExtensions.RebindingOperation()
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithExpectedControlType<KeyControl>()
                .WithCancelingThrough(KeyboardBindings.EscapePath)
                .WithMatchingEventsBeingSuppressed()
                .OnApplyBinding((operation, _) => result = KeyboardBindings.Rebind(action, index, (KeyControl)operation.selectedControl))
                .OnComplete(operation =>
                {
                    FinishCapture(operation);
                    RefreshGlyphs();
                    status.text = string.IsNullOrEmpty(result) ? $"已更新「{label}」。" : result;
                })
                .OnCancel(operation =>
                {
                    FinishCapture(operation);
                    status.text = Instructions;
                });
            capture.Start();
        }

        private void FinishCapture(InputActionRebindingExtensions.RebindingOperation operation)
        {
            capture = null;
            operation.Dispose();
            if (captureEvents != null) captureEvents.sendNavigationEvents = restoreNavigation;
            captureEvents = null;
        }

        private RectTransform Horizontal(string name, Transform parent, float height)
        {
            var root = Node(name, parent);
            root.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = height;
            var row = root.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.spacing = 6f;
            row.childControlWidth = row.childControlHeight = row.childForceExpandHeight = true;
            row.childForceExpandWidth = false;
            return root;
        }

        private UnityEngine.UI.Button TextButton(string label, Transform parent, UnityEngine.Events.UnityAction clicked)
        {
            var root = Node(label, parent);
            root.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            var image = root.gameObject.AddComponent<UnityEngine.UI.Image>();
            var button = root.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            Style(button, ButtonColor);
            button.onClick.AddListener(clicked);
            var text = Text("Label", root, 27f, TextAlignmentOptions.Center);
            text.text = label;
            Stretch(text.rectTransform, Vector2.zero, Vector2.zero);
            return button;
        }

        private static void Style(UnityEngine.UI.Button button, Color normal)
        {
            var colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = Color.Lerp(normal, Accent, 0.45f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = Accent;
            button.colors = colors;
        }

        private TMP_Text Text(string name, Transform parent, float size, TextAlignmentOptions alignment)
        {
            var label = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = Paper;
            label.raycastTarget = false;
            label.richText = false;
            return label;
        }

        private static RectTransform Node(string name, Transform parent)
        {
            var node = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            node.SetParent(parent, false);
            return node;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = min;
            rect.offsetMax = max;
        }
    }
}
