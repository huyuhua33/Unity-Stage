using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    // Minimal live gamepad viewer, bottom-right, no backdrop. Idle = white outline, pressed = solid white.
    // Shown only while the gamepad is the active device.
    public sealed class GamepadInputDisplay : MonoBehaviour
    {
        private const float Margin = 36f, StickTravel = 10f, Deadzone = 0.04f;
        private static readonly Color White = new(1f, 1f, 1f, 0.9f), Hollow = new(1f, 1f, 1f, 0.08f), InkOn = new(0.1f, 0.08f, 0.14f, 0.95f);
        private static readonly Color ShadowColor = new(0f, 0f, 0f, 0.45f);

        private readonly List<(Image fill, Text label, Func<Gamepad, bool> on)> buttons = new();
        private readonly List<(Image fill, Text label, Func<Gamepad, float> value)> triggers = new();
        private readonly List<(RectTransform knob, Func<Gamepad, Vector2> axis)> sticks = new();
        private CanvasGroup group;
        private Sprite disc, ring, box, frame;
        private Font font;

#if OMDB_SHOW_GAMEPAD_INPUT
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (FindAnyObjectByType<GamepadInputDisplay>() != null) return;
            var go = new GameObject("Gamepad Input Display");
            DontDestroyOnLoad(go);
            go.AddComponent<GamepadInputDisplay>();
        }
#endif

        private void Awake()
        {
            disc = MakeSprite(64, true, false); ring = MakeSprite(64, true, true);
            box = MakeSprite(32, false, false); frame = MakeSprite(32, false, true);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            group = gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;

            // Layout space: 300 x 190, origin at centre, anchored bottom-right.
            var root = Rect("Pad", transform, new Vector2(300f, 190f), Vector2.zero);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 0f);
            root.anchoredPosition = new Vector2(-Margin, Margin);

            Trigger(root, "LT", new Vector2(-100f, 80f), p => p.leftTrigger.ReadValue());
            Trigger(root, "RT", new Vector2(100f, 80f), p => p.rightTrigger.ReadValue());
            Button(root, "LB", new Vector2(-100f, 54f), new Vector2(64f, 20f), false, p => p.leftShoulder.isPressed);
            Button(root, "RB", new Vector2(100f, 54f), new Vector2(64f, 20f), false, p => p.rightShoulder.isPressed);
            Button(root, "", new Vector2(-18f, 14f), new Vector2(20f, 12f), false, p => p.selectButton.isPressed);
            Button(root, "", new Vector2(18f, 14f), new Vector2(20f, 12f), false, p => p.startButton.isPressed);

            Stick(root, new Vector2(-100f, -4f), p => p.leftStick.ReadValue(), p => p.leftStickButton.isPressed);
            Stick(root, new Vector2(40f, -60f), p => p.rightStick.ReadValue(), p => p.rightStickButton.isPressed);

            var d = new Vector2(-40f, -60f); var dv = new Vector2(14f, 18f); var dh = new Vector2(18f, 14f);
            Button(root, "", d + new Vector2(0f, 17f), dv, false, p => p.dpad.up.isPressed);
            Button(root, "", d + new Vector2(0f, -17f), dv, false, p => p.dpad.down.isPressed);
            Button(root, "", d + new Vector2(-17f, 0f), dh, false, p => p.dpad.left.isPressed);
            Button(root, "", d + new Vector2(17f, 0f), dh, false, p => p.dpad.right.isPressed);

            var f = new Vector2(100f, -6f); var fs = new Vector2(24f, 24f); const float o = 23f;
            Button(root, "Y", f + new Vector2(0f, o), fs, true, p => p.buttonNorth.isPressed);
            Button(root, "X", f + new Vector2(-o, 0f), fs, true, p => p.buttonWest.isPressed);
            Button(root, "B", f + new Vector2(o, 0f), fs, true, p => p.buttonEast.isPressed);
            Button(root, "A", f + new Vector2(0f, -o), fs, true, p => p.buttonSouth.isPressed);
        }

        private void OnEnable() { ControlPrompts.Changed += Refresh; Refresh(); }
        private void OnDisable() => ControlPrompts.Changed -= Refresh;
        private void Refresh() { if (group != null) group.alpha = ControlPrompts.UsingGamepad && Gamepad.current != null ? 1f : 0f; }

        private void Update()
        {
            var pad = Gamepad.current;
            if (pad == null || group.alpha <= 0f) return;
            foreach (var (fill, label, on) in buttons)
            {
                bool lit = on(pad);
                fill.color = lit ? White : Hollow;
                if (label != null) label.color = lit ? InkOn : White;
            }
            foreach (var (fill, label, value) in triggers) { float v = value(pad); fill.fillAmount = v; label.color = v > 0.5f ? InkOn : White; }
            foreach (var (knob, axis) in sticks) knob.anchoredPosition = axis(pad) * StickTravel;
        }

        // Outline + fill pair; the fill lights up while pressed.
        private Image Shape(RectTransform r, bool round)
        {
            var fill = r.gameObject.AddComponent<Image>(); fill.sprite = round ? disc : box; fill.type = round ? Image.Type.Simple : Image.Type.Sliced; fill.color = Hollow; fill.raycastTarget = false;
            var edge = Rect("Edge", r, Vector2.zero, Vector2.zero); edge.anchorMin = Vector2.zero; edge.anchorMax = Vector2.one;
            var img = edge.gameObject.AddComponent<Image>(); img.sprite = round ? ring : frame; img.type = round ? Image.Type.Simple : Image.Type.Sliced; img.color = White; img.raycastTarget = false;
            var shadow = edge.gameObject.AddComponent<Shadow>(); shadow.effectColor = ShadowColor; shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return fill;
        }

        private void Button(RectTransform parent, string label, Vector2 pos, Vector2 size, bool round, Func<Gamepad, bool> on)
        {
            var r = Rect(label == "" ? "Button" : label, parent, size, pos);
            var fill = Shape(r, round);
            buttons.Add((fill, label == "" ? null : Label(r, label, round ? 13f : 11f), on));
        }

        private void Trigger(RectTransform parent, string label, Vector2 pos, Func<Gamepad, float> value)
        {
            var size = new Vector2(64f, 18f);
            var r = Rect(label, parent, size, pos);
            Shape(r, false);
            var bar = Rect("Fill", r, Vector2.zero, Vector2.zero); bar.anchorMin = Vector2.zero; bar.anchorMax = Vector2.one;
            bar.SetAsFirstSibling();
            var fill = bar.gameObject.AddComponent<Image>(); fill.sprite = box; fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = label == "LT" ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 0f; fill.color = White; fill.raycastTarget = false;
            triggers.Add((fill, Label(r, label, 11f), value));
        }

        private void Stick(RectTransform parent, Vector2 pos, Func<Gamepad, Vector2> axis, Func<Gamepad, bool> pressed)
        {
            var r = Rect("Stick", parent, new Vector2(40f, 40f), pos);
            Shape(r, true);
            var knob = Rect("Knob", r, new Vector2(18f, 18f), Vector2.zero);
            buttons.Add((Shape(knob, true), null, p => pressed(p) || axis(p).sqrMagnitude > Deadzone));
            sticks.Add((knob, axis));
        }

        private Text Label(RectTransform parent, string text, float size)
        {
            var r = Rect("Label", parent, Vector2.zero, Vector2.zero); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = Mathf.RoundToInt(size); t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter; t.color = White; t.raycastTarget = false;
            return t;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 pos)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false); r.sizeDelta = size; r.anchoredPosition = pos;
            return r;
        }

        // Antialiased disc / ring, or rounded box / frame with 9-slice borders.
        private static Sprite MakeSprite(int n, bool round, bool outline)
        {
            const float stroke = 2f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float radius = round ? n * 0.5f : 7f;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, n - radius), cy = Mathf.Clamp(y + 0.5f, radius, n - radius);
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - dist + 0.5f);
                    if (outline) a *= Mathf.Clamp01(dist - (radius - stroke) + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            float b = round ? 0f : radius + 1f;
            return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }
    }
}
