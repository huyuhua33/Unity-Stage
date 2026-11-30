using System;
using UnityEngine;

namespace OverMyDeadBody
{
    [CreateAssetMenu(menuName = "Over My Dead Body/Narrative Sequence")]
    public sealed class NarrativeSequence : ScriptableObject
    {
        public enum StepKind { Dialogue, Delay, Cue, Card }

        [Serializable]
        public sealed class Step
        {
            public StepKind kind;
            [Tooltip("Stable text-table key; fallback text is used until a resolver is supplied.")]
            public string lineId;
            public string speaker;
            [TextArea(2, 5)] public string text;
            [Min(0f)] public float seconds = 1f;
            [Tooltip("For dialogue, reveal this many characters per beat, seconds apart. Empty uses normal typing.")]
            public int[] revealBeats = Array.Empty<int>();
            public string cue;
            [Tooltip("Wait for CompleteCue(cue), e.g. a Timeline stopped event or animation event.")]
            public bool waitForCompletion;

            public bool IsLine => kind == StepKind.Dialogue || kind == StepKind.Card;
        }

        [SerializeField] private Step[] steps = Array.Empty<Step>();
        public int Count => steps?.Length ?? 0;
        public Step GetStep(int index) => steps[index];

        public bool Validate(out string error)
        {
            error = null;
            if (Count == 0) error = "The sequence has no steps.";
            for (int i = 0; i < Count && error == null; i++)
            {
                Step step = steps[i];
                if (step == null) error = $"Step {i} is null.";
                else if (step.IsLine && string.IsNullOrWhiteSpace(step.text) &&
                         string.IsNullOrWhiteSpace(step.lineId)) error = $"Dialogue {i} has no text or line ID.";
                else if (step.kind == StepKind.Cue && string.IsNullOrWhiteSpace(step.cue))
                    error = $"Cue {i} has no ID.";
            }
            return error == null;
        }
    }
}
