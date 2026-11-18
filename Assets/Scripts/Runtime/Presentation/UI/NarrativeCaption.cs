using TMPro;
using UnityEngine;

namespace OverMyDeadBody
{
    // Automatically paged collision quips. Never takes actor control or consumes advance input.
    public sealed class NarrativeCaption : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text text;
        [SerializeField, Min(1f)] private float pageSeconds = 3f;
        private NarrativeSequence sequence;
        private int line;
        private float remaining;
        public bool IsShowing => sequence != null;
        public string CurrentText => text.text;
        private void Awake() => Hide();
        public void Show(NarrativeSequence value)
        {
            if (value == null) return;
            sequence = value;
            line = -1;
            group.alpha = 1f;
            ShowNextLine();
        }
        private void ShowNextLine()
        {
            while (++line < sequence.Count)
            {
                var step = sequence.GetStep(line);
                if (step.kind != NarrativeSequence.StepKind.Dialogue) continue;
                text.text = string.IsNullOrEmpty(step.speaker) ? step.text : step.speaker + "：" + step.text;
                text.pageToDisplay = 1;
                text.ForceMeshUpdate();
                remaining = pageSeconds;
                return;
            }
            Hide();
        }
        private void Update()
        {
            if (!IsShowing || (remaining -= Time.unscaledDeltaTime) > 0f) return;
            if (text.pageToDisplay < text.textInfo.pageCount)
            {
                text.pageToDisplay++;
                remaining = pageSeconds;
            }
            else ShowNextLine();
        }
        public void Hide()
        {
            sequence = null;
            if (group != null) group.alpha = 0f;
        }
        private void OnDisable() => Hide();
    }
}
