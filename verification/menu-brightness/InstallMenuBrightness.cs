using System;
using System.Linq;
using OverMyDeadBody;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class InstallMenuBrightness
{
    private const string PrefabPath = "Assets/Prefabs/Presentation/Simple Game Menu.prefab";
    private static readonly Color Gold = new Color32(225, 179, 93, 255);
    private static readonly Color Paper = new Color32(247, 237, 214, 255);
    private static RectTransform Node(string name, Transform parent, params Type[] types)
    {
        var go = new GameObject(name, new[] { typeof(RectTransform) }.Concat(types).ToArray());
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }
    private static void Rect(RectTransform rect, Vector2 min, Vector2 max, Vector2 size, Vector2 position)
    {
        rect.anchorMin = min; rect.anchorMax = max; rect.pivot = Vector2.one * 0.5f;
        rect.sizeDelta = size; rect.anchoredPosition = position;
    }
    private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string text, Color colour)
    {
        var rect = Node(name, parent, typeof(TextMeshProUGUI));
        var label = rect.GetComponent<TextMeshProUGUI>();
        label.font = font; label.fontSize = 21f; label.color = colour;
        label.text = text; label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        return label;
    }
    private static UnityEngine.UI.Image Image(string name, Transform parent, Color colour)
    {
        var rect = Node(name, parent, typeof(UnityEngine.UI.Image));
        var image = rect.GetComponent<UnityEngine.UI.Image>();
        image.color = colour; image.raycastTarget = false;
        return image;
    }
    public static string Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Install outside Play Mode.");
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var menu = root.GetComponent<SimpleGameMenu>();
            var menuData = new SerializedObject(menu);
            var main = (GameObject)menuData.FindProperty("mainPanel").objectReferenceValue;
            var group = main.GetComponentInChildren<UnityEngine.UI.VerticalLayoutGroup>(true);
            var content = group.transform;
            var font = content.GetComponentsInChildren<TMP_Text>(true).First().font;
            var returnButton = content.GetComponentsInChildren<UnityEngine.UI.Button>(true).Single(b => b.name == "Return To Title Button");
            var brightness = root.GetComponent<GameBrightness>() ?? root.AddComponent<GameBrightness>();
            var row = content.Find("Brightness");
            UnityEngine.UI.Slider slider;
            TMP_Text percent;
            if (row == null)
            {
                var rect = Node("Brightness", content, typeof(UnityEngine.UI.LayoutElement));
                rect.SetSiblingIndex(returnButton.transform.GetSiblingIndex());
                row = rect;
                var element = rect.GetComponent<UnityEngine.UI.LayoutElement>();
                element.minHeight = element.preferredHeight = 80f;
                element.flexibleHeight = 0f;
                var label = Label("Label", row, font, "BRIGHTNESS", Gold);
                label.fontStyle = FontStyles.Bold;
                Rect(label.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(-100f, 28f), new Vector2(-50f, -14f));
                percent = Label("Value", row, font, "100%", Paper);
                percent.alignment = TextAlignmentOptions.MidlineRight;
                Rect(percent.rectTransform, Vector2.one, Vector2.one, new Vector2(90f, 28f), new Vector2(-45f, -14f));

                var sliderRect = Node("Slider", row, typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Slider));
                Rect(sliderRect, Vector2.zero, Vector2.right, new Vector2(0f, 46f), new Vector2(0f, 23f));
                var hitArea = sliderRect.GetComponent<UnityEngine.UI.Image>();
                hitArea.color = Color.clear; hitArea.raycastTarget = true;
                slider = sliderRect.GetComponent<UnityEngine.UI.Slider>();
                slider.minValue = -1f; slider.maxValue = 1f; slider.value = 0f;
                slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
                var background = Image("Track", sliderRect, new Color32(65, 74, 96, 255));
                Rect(background.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 8f), Vector2.zero);
                var fillArea = Node("Fill Area", sliderRect);
                Rect(fillArea, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 8f), Vector2.zero);
                var fill = Image("Fill", fillArea, Gold);
                Rect(fill.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                slider.fillRect = fill.rectTransform;
                var handleArea = Node("Handle Area", sliderRect);
                Rect(handleArea, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 30f), Vector2.zero);
                var handle = Image("Handle", handleArea, Paper);
                Rect(handle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(20f, 0f), Vector2.zero);
                slider.handleRect = handle.rectTransform; slider.targetGraphic = handle;
                var colours = slider.colors;
                colours.normalColor = Paper; colours.highlightedColor = Gold; colours.selectedColor = Gold;
                colours.pressedColor = new Color32(194, 149, 70, 255); slider.colors = colours;
            }
            else
            {
                slider = row.GetComponentInChildren<UnityEngine.UI.Slider>(true);
                percent = row.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Value");
            }
            var settings = new SerializedObject(brightness);
            settings.FindProperty("slider").objectReferenceValue = slider;
            settings.FindProperty("valueLabel").objectReferenceValue = percent;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var card = main.GetComponent<RectTransform>();
            card.sizeDelta = new Vector2(card.sizeDelta.x, 920f);
            var selectables = Enumerable.Range(0, content.childCount).Select(i => content.GetChild(i))
                .Select(t => t.GetComponent<UnityEngine.UI.Selectable>() ?? t.GetComponentInChildren<UnityEngine.UI.Selectable>(true))
                .Where(s => s != null).ToArray();
            for (int i = 0; i < selectables.Length; i++)
            {
                var nav = selectables[i].navigation; nav.mode = UnityEngine.UI.Navigation.Mode.Explicit;
                nav.selectOnUp = selectables[(i + selectables.Length - 1) % selectables.Length];
                nav.selectOnDown = selectables[(i + 1) % selectables.Length];
                nav.selectOnLeft = nav.selectOnRight = null;
                selectables[i].navigation = nav;
            }
            if (slider.fillRect == null || slider.handleRect == null || selectables.Length != 6)
                throw new Exception("Brightness controls or menu navigation incomplete.");
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            return "Added BRIGHTNESS slider to the existing shared menu; 50%–200%, neutral at the centre. Existing buttons and events retained.";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
