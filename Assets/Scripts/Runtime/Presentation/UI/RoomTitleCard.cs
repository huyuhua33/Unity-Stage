using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody
{
    // Room number and name, shown the first time the player enters each room of a day.
    public sealed class RoomTitleCard : MonoBehaviour
    {
        public static bool Enabled = true;
        private const float FadeIn = 0.18f, Hold = 0.9f, FadeOut = 0.45f, Rise = 18f;

        private static RoomTitleCard host;
        private static readonly HashSet<string> seen = new();
        private TextMeshProUGUI label, shadow;
        private RectTransform rect;
        private float age = -1f;

        public static string LastShown { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            host = null; seen.Clear(); LastShown = null;
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
            // The DontSave card would otherwise survive into edit mode.
            Application.quitting -= Shutdown; Application.quitting += Shutdown;
        }

        private static void Shutdown() { if (host != null) Destroy(host.gameObject); host = null; }

        private static void OnLoaded(Scene scene, LoadSceneMode mode) { if (mode == LoadSceneMode.Single) ForgetScene(scene.name); }

        // Called by RoomCameraController whenever the framed room changes. Shows the design numbering and name, e.g. "3-1　留位置".
        public static void Entered(string roomId)
        {
            if (!Enabled || string.IsNullOrEmpty(roomId)) return;
            string scene = SceneManager.GetActiveScene().name;
            if (!seen.Add(scene + "#" + roomId)) return;
            string text = null;
            foreach (var room in FindObjectsByType<Day3Room>())
                if (room.id == roomId) { text = room.DisplayName.Trim(); break; }
            text ??= roomId.StartsWith("L") ? roomId.Substring(1) : roomId;
            Host().Show(text);
        }

        // Restarting a day (scene reload) shows the cards again.
        public static void ForgetScene(string scene) => seen.RemoveWhere(k => k.StartsWith(scene + "#"));

        private static RoomTitleCard Host()
        {
            if (host != null) return host;
            var go = new GameObject("Room Title Card") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 400;
            var scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            host = go.AddComponent<RoomTitleCard>();
            var root = new GameObject("Card", typeof(RectTransform));
            root.transform.SetParent(go.transform, false);
            host.rect = (RectTransform)root.transform;
            host.rect.anchorMin = host.rect.anchorMax = new Vector2(0.5f, 0.84f); host.rect.sizeDelta = new Vector2(1400, 140);
            // A dark copy underneath instead of an outline: both use the font's shared material, so new glyphs always show.
            host.shadow = Label(root.transform, "Shadow", new Vector2(5f, -5f), new Color(0.08f, 0.06f, 0.11f, 0.85f));
            host.label = Label(root.transform, "Label", Vector2.zero, Color.white);
            host.SetAlpha(0f);
            return host;
        }

        private static TextMeshProUGUI Label(Transform parent, string name, Vector2 offset, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = offset;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.alignment = TextAlignmentOptions.Center; t.fontSize = 80; t.characterSpacing = 4f; t.raycastTarget = false; t.color = color;
            return t;
        }

        private void SetAlpha(float a) { label.alpha = a; shadow.alpha = a * 0.85f; }

        private void Show(string text)
        {
            var font = FindNaikai();
            if (font != null && label.font != font) { label.font = font; shadow.font = font; }
            label.text = shadow.text = text; age = 0f; LastShown = text;
            GameSfx.Play("room");
        }

        private static TMP_FontAsset FindNaikai()
        {
            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.font != null && t.font.name.Contains("Naikai")) return t.font;
            return null;
        }

        private void Update()
        {
            if (age < 0f) return;
            age += Time.unscaledDeltaTime;
            float a = age < FadeIn ? age / FadeIn : age < FadeIn + Hold ? 1f : 1f - (age - FadeIn - Hold) / FadeOut;
            SetAlpha(Mathf.Clamp01(a));
            rect.anchoredPosition = new Vector2(0f, -Rise * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / (FadeIn * 2f)))));
            if (age > FadeIn + Hold + FadeOut) { age = -1f; SetAlpha(0f); }
        }
    }
}
