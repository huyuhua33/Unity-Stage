using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    internal sealed class BodyRecallHint : MonoBehaviour
    {
        private Day3BodyController bodies;
        private TMP_Text binding;
        private Canvas canvas;
        private Camera roomCamera;
        private CanvasGroup opacity;
        internal static void Install(Day3BodyController bodies, TMP_FontAsset font, Sprite keycap)
        {
            var root = new GameObject("Body Recall Hint", typeof(RectTransform), typeof(Canvas));
            var hint = root.AddComponent<BodyRecallHint>();
            hint.bodies = bodies;
            root.transform.SetParent(bodies.transform, false);
            hint.roomCamera = Camera.main;
            hint.opacity = root.AddComponent<CanvasGroup>();
            hint.opacity.blocksRaycasts = hint.opacity.interactable = false;
            hint.canvas = root.GetComponent<Canvas>();
            hint.canvas.renderMode = RenderMode.WorldSpace;
            hint.canvas.sortingOrder = 46;
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(160, 46);
            rect.pivot = new Vector2(0.5f, 0);
            rect.localScale = Vector3.one * 0.009f;
            var badge = root.AddComponent<Image>();
            badge.sprite = Resources.Load<Sprite>("Presentation/Recall Hint");
            badge.raycastTarget = false;
            var cap = Child<Image>(rect, "Button", new Vector2(-46, 3), new Vector2(42, 36));
            cap.sprite = keycap;
            cap.preserveAspect = true;
            hint.binding = Text(rect, font, "Binding", new Vector2(-46, 5), new Vector2(33, 26), 20);
            hint.binding.color = new Color32(42, 36, 40, 255);
            Text(rect, font, "Recall", new Vector2(15, 4), new Vector2(88, 32), 24).text = "回收";
            hint.Refresh();
            hint.canvas.enabled = false;
        }

        private static T Child<T>(RectTransform parent, string name, Vector2 position, Vector2 size) where T : Graphic
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
            child.rectTransform.SetParent(parent, false);
            child.rectTransform.anchoredPosition = position;
            child.rectTransform.sizeDelta = size;
            child.raycastTarget = false;
            return child;
        }

        private static TMP_Text Text(RectTransform parent, TMP_FontAsset font, string name, Vector2 position, Vector2 size, float maximum)
        {
            var text = Child<TextMeshProUGUI>(parent, name, position, size);
            text.font = font;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 10f;
            text.fontSizeMax = maximum;
            return text;
        }

        private void OnEnable() => ControlPrompts.Changed += Refresh;
        private void OnDisable() => ControlPrompts.Changed -= Refresh;
        private void Refresh()
        {
            if (binding != null) binding.text = ControlPrompts.Label("Player/Shadow");
        }

        private void LateUpdate()
        {
            var target = bodies.RecallTarget;
            canvas.enabled = target != null;
            if (target == null) return;

            float distance = Vector2.Distance(bodies.transform.position, target.position);
            opacity.alpha = Mathf.SmoothStep(0.5f, 1f, Mathf.InverseLerp(1.2f, 2.4f, distance));

            float side = 1f;
            if (roomCamera != null && roomCamera.WorldToViewportPoint(target.position + Vector3.right * 2f).x > 0.98f)
                side = -1f;
            transform.position = target.position + new Vector3(side * 1.24f, -0.1f, 0f);
        }
    }
}
