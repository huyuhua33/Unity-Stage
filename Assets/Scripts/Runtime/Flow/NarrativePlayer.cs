using System;
using UnityEngine;
using UnityEngine.Events;

namespace OverMyDeadBody
{
    // Scene-local execution state. Shared sequence assets never contain play progress or scene objects.
    [DisallowMultipleComponent]
    public sealed class NarrativePlayer : MonoBehaviour
    {
        [SerializeField] private DialogueView view;
        [SerializeField] private DialogueView cardView;
        [SerializeField] private bool lockActor = true;
        [SerializeField] private UnityEvent onStarted = new();
        [SerializeField] private UnityEvent onCompleted = new();
        [SerializeField] private UnityEvent onCancelled = new();
        [SerializeField] private UnityEvent<string> onCue = new();

        public event Action Started;
        public event Action<bool> Finished;
        public event Action<string> CueRequested;
        public Func<string, string, string> ResolveText { get; set; }
        public bool IsPlaying => Sequence != null;
        public NarrativeSequence Sequence { get; private set; }
        public object Owner { get; private set; }
        public int StepIndex { get; private set; } = -1;
        public string WaitingCue { get; private set; }
        public DialogueView View => currentView != null ? currentView : view;
        public PlatformerMotor Actor => actor;

        private PlatformerMotor actor;
        private PlatformerInput input;
        private Rigidbody2D body;
        private DialogueView currentView;
        private bool restoreInput, acquiredMotion, advancePending, ending, yieldedMotion, cueCompletionPending;
        private float remaining;

        public bool TryPlay(NarrativeSequence sequence, PlatformerMotor target = null, object owner = null)
        {
            if (!isActiveAndEnabled || IsPlaying || ending || sequence == null || view == null ||
                !sequence.Validate(out _)) return false;
            if (lockActor && target != null && !target.TryAcquireMotion(this)) return false;
            actor = target;
            acquiredMotion = lockActor && actor != null;
            if (actor != null)
            {
                actor.Respawned += Cancel;
                actor.MotionInterrupted += Cancel;
                if (acquiredMotion)
                {
                    input = actor.GetComponent<PlatformerInput>();
                    body = actor.GetComponent<Rigidbody2D>();
                    restoreInput = input != null && input.enabled;
                    if (restoreInput) input.enabled = false;
                    body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                }
            }
            Sequence = sequence;
            Owner = owner;
            StepIndex = -1;
            advancePending = true;
            Started?.Invoke();
            if (IsPlaying) onStarted.Invoke();
            return IsPlaying;
        }

        private void Update()
        {
            if (!IsPlaying || SimpleGameMenu.BlocksGameplayInput) return;
            if (cueCompletionPending)
            {
                CompleteCue(WaitingCue);
                return;
            }
            if (acquiredMotion && (actor == null || !actor.isActiveAndEnabled)) { Cancel(); return; }
            if (advancePending)
            {
                advancePending = false;
                EnterNextStep();
                return;
            }
            if (StepIndex >= 0 && Sequence.GetStep(StepIndex).kind == NarrativeSequence.StepKind.Delay)
            {
                remaining -= Time.unscaledDeltaTime;
                if (remaining <= 0f) advancePending = true;
            }
        }

        private void EnterNextStep()
        {
            if (++StepIndex >= Sequence.Count) { End(true); return; }
            NarrativeSequence.Step step = Sequence.GetStep(StepIndex);
            WaitingCue = null;
            currentView?.Hide();
            currentView = null;
            switch (step.kind)
            {
                case NarrativeSequence.StepKind.Dialogue:
                case NarrativeSequence.StepKind.Card:
                    currentView = step.kind == NarrativeSequence.StepKind.Card && cardView != null ? cardView : view;
                    string text = ResolveText?.Invoke(step.lineId, step.text) ?? step.text;
                    currentView.Show(step.speaker, KeyboardBindings.ResolvePrompts(text), step.revealBeats, step.seconds);
                    break;
                case NarrativeSequence.StepKind.Delay:
                    remaining = Mathf.Max(0f, step.seconds);
                    break;
                case NarrativeSequence.StepKind.Cue:
                    // Set the wait before dispatch: receivers may complete synchronously.
                    WaitingCue = step.waitForCompletion ? step.cue : null;
                    advancePending = !step.waitForCompletion;
                    CueRequested?.Invoke(step.cue);
                    if (IsPlaying) onCue.Invoke(step.cue);
                    break;
            }
        }

        public void Advance()
        {
            if (!IsPlaying || advancePending || StepIndex < 0 ||
                currentView == null) return;
            if (currentView.Advance()) advancePending = true;
        }

        public void CompleteCue(string cue)
        {
            if (!IsPlaying || string.IsNullOrEmpty(WaitingCue) || WaitingCue != cue) return;
            if (yieldedMotion)
            {
                if (!TryResumeMotion(cue)) { cueCompletionPending = true; return; }
            }
            cueCompletionPending = false;
            WaitingCue = null;
            advancePending = true;
        }

        // Allow an authored action to use the normal ability controller while dialogue input stays suspended.
        public bool TryYieldMotion(string cue)
        {
            if (!IsPlaying || WaitingCue != cue || !acquiredMotion || actor == null) return false;
            actor.ReleaseMotion(this);
            acquiredMotion = false;
            yieldedMotion = true;
            return true;
        }

        // A cue may guide the remainder of an action without advancing the sequence yet.
        public bool TryResumeMotion(string cue)
        {
            if (!IsPlaying || WaitingCue != cue || actor == null) return false;
            if (acquiredMotion) return true;
            if (!yieldedMotion || !actor.TryAcquireMotion(this)) return false;
            acquiredMotion = true;
            yieldedMotion = false;
            return true;
        }

        public void Cancel() { if (IsPlaying) End(false); }
        public void CancelOwned(object owner) { if (ReferenceEquals(Owner, owner)) Cancel(); }
        private void OnDisable() => Cancel();

        private void End(bool completed)
        {
            ending = true;
            Sequence = null;
            Owner = null;
            WaitingCue = null;
            advancePending = false;
            yieldedMotion = cueCompletionPending = false;
            StepIndex = -1;
            currentView?.Hide();
            currentView = null;
            if (actor != null)
            {
                actor.Respawned -= Cancel;
                actor.MotionInterrupted -= Cancel;
                if (acquiredMotion) actor.ReleaseMotion(this);
            }
            if (restoreInput && input != null) input.enabled = true;
            actor = null;
            input = null;
            body = null;
            restoreInput = acquiredMotion = false;
            try
            {
                Finished?.Invoke(completed);
                if (completed) onCompleted.Invoke(); else onCancelled.Invoke();
            }
            finally { ending = false; }
        }
    }
}
