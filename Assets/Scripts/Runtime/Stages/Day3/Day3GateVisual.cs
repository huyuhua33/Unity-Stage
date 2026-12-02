using System;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class Day3GateVisual : MonoBehaviour
    {
        [SerializeField] private Sprite[] loweringFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] warningFrames = Array.Empty<Sprite>();
        [SerializeField] private bool alignToSourceCanvas;
        [SerializeField] private GameObject gateCollider;

        // Match the frame timing of the two imported previews.
        private const float LoweringFrameSeconds = 0.06f;
        private const float WarningFrameSeconds = 0.09f;

        private SpriteRenderer visual;
        private Sprite raisedSprite;
        private Vector3 bottomLeft;
        private bool closed = true;
        private float loweringFrame, warningFrame;
        internal bool ControlsCollision => gateCollider != null;

        private void Awake()
        {
            var renderer = GetComponent<SpriteRenderer>();
            if (renderer.sprite == null || loweringFrames.Length == 0)
            {
                enabled = false;
                return;
            }

            visual = renderer;
            raisedSprite = visual.sprite;
            bottomLeft = transform.localPosition - PivotOffset(raisedSprite);
            SetClosed(closed, immediate: true);
        }

        public void SetClosed(bool value, bool immediate = false)
        {
            closed = value;
            warningFrame = 0f;
            // Keep the passage blocked until the opening animation clears it.
            if (gateCollider != null)
                gateCollider.SetActive(closed || (!immediate && loweringFrame < loweringFrames.Length - 1));
            if (!immediate || visual == null)
                return;

            loweringFrame = closed ? 0 : loweringFrames.Length - 1;
            Draw(closed ? raisedSprite : loweringFrames[^1]);
        }

        private void Update()
        {
            float target = closed ? 0 : loweringFrames.Length - 1;
            if (loweringFrame != target)
            {
                loweringFrame = Mathf.MoveTowards(loweringFrame, target, Time.deltaTime / LoweringFrameSeconds);
                Draw(loweringFrames[Mathf.RoundToInt(loweringFrame)]);
                if (!closed && loweringFrame == target && gateCollider != null)
                    gateCollider.SetActive(false);
            }
            else if (closed && warningFrames.Length > 0)
            {
                warningFrame = Mathf.Repeat(warningFrame + Time.deltaTime / WarningFrameSeconds, warningFrames.Length);
                Draw(warningFrames[(int)warningFrame]);
            }
        }

        private Vector3 PivotOffset(Sprite sprite)
        {
            Vector2 pivot = sprite.pivot;
            if (alignToSourceCanvas) pivot += sprite.rect.position;
            return Vector3.Scale(pivot / sprite.pixelsPerUnit, transform.localScale);
        }

        private void Draw(Sprite sprite)
        {
            if (visual.sprite == sprite)
                return;

            visual.sprite = sprite;
            // The retraction frames are trimmed at the top. Keep their base on the same platform.
            transform.localPosition = bottomLeft + PivotOffset(sprite);
        }
    }
}
