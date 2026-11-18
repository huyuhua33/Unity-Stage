using System;
using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    // One scene's authored entries and queue; stage subclasses only supply real gameplay conditions.
    public abstract class LevelNarrative : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public NarrativeSequence sequence;
            public bool onEnter;
        }
        [Serializable]
        public sealed class CaptionBinding
        {
            public string cue;
            public NarrativeSequence sequence;
        }

        [SerializeField] private NarrativePlayer player;
        [SerializeField] private PlatformerMotor actor;
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [SerializeField] private NarrativeCaption caption;
        [SerializeField] private CaptionBinding[] captions = Array.Empty<CaptionBinding>();
        private readonly Queue<Entry> pending = new();
        private readonly HashSet<string> requested = new();
        private readonly HashSet<string> completed = new();
        private Entry current;
        private LevelProgressController progress;
        public PlatformerMotor Actor => actor;
        public NarrativePlayer Player => player;
        public string CurrentEntry => current?.id;
        public event Action<string> EntryCompleted;

        protected virtual void OnEnable()
        {
            if (actor == null || player == null) return;
            actor.Respawned += OnRespawn;
            player.Finished += OnFinished;
            player.Started += OnStarted;
            player.CueRequested += OnCue;
            progress = actor.GetComponent<LevelProgressController>();
            if (progress != null) progress.Restarted += ResetStory;
        }
        protected virtual void Start() => QueueOpening();
        protected virtual void PollSignals() { }
        private void QueueOpening()
        {
            foreach (Entry entry in entries) if (entry.onEnter) Request(entry.id);
        }
        public bool HasCompleted(string id) => completed.Contains(id);
        public void Request(string id)
        {
            if (!isActiveAndEnabled || completed.Contains(id) || requested.Contains(id)) return;
            foreach (Entry entry in entries)
            {
                if (entry.id != id || entry.sequence == null) continue;
                requested.Add(id);
                pending.Enqueue(entry);
                return;
            }
        }
        private void Update()
        {
            if (actor == null || player == null) return;
            PollSignals();
            if (current != null || pending.Count == 0 || player.IsPlaying || !actor.IsGrounded) return;
            Entry next = pending.Peek();
            if (!player.TryPlay(next.sequence, actor, this)) return;
            current = pending.Dequeue();
        }
        private void OnCue(string cue)
        {
            if (caption == null) return;
            foreach (CaptionBinding binding in captions)
                if (binding.cue == cue) { caption.Show(binding.sequence); return; }
        }
        private void OnStarted() { if (caption != null) caption.Hide(); }
        private void OnFinished(bool success)
        {
            if (current == null) return;
            string id = current.id;
            current = null;
            requested.Remove(id);
            if (!success) return;
            completed.Add(id);
            EntryCompleted?.Invoke(id);
        }
        protected virtual void OnRespawn()
        {
            if (player != null) player.CancelOwned(this);
            pending.Clear();
            requested.Clear();
            current = null;
        }
        public void ResetStory()
        {
            OnRespawn();
            completed.Clear();
            QueueOpening();
        }
        protected virtual void OnDisable()
        {
            OnRespawn();
            if (actor != null) actor.Respawned -= OnRespawn;
            if (player != null) { player.Finished -= OnFinished; player.CueRequested -= OnCue; player.Started -= OnStarted; }
            if (progress != null) progress.Restarted -= ResetStory;
        }
    }
}
