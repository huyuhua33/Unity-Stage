using System;
using UnityEngine;
using UnityEngine.Playables;

namespace OverMyDeadBody
{
    // Scene bindings keep Animator/Timeline references out of shared narrative data.
    [DisallowMultipleComponent]
    public sealed class NarrativeAnimationBridge : MonoBehaviour
    {
        [Serializable]
        public sealed class Binding
        {
            public string cue;
            public Animator animator;
            public string animatorTrigger;
            public PlayableDirector timeline;
        }
        [SerializeField] private NarrativePlayer player;
        [SerializeField] private Binding[] bindings = Array.Empty<Binding>();
        private PlayableDirector activeTimeline;
        private string activeCue;

        private void OnEnable()
        {
            if (player == null) return;
            player.CueRequested += Play;
            player.Finished += OnFinished;
        }
        private void Play(string cue)
        {
            foreach (Binding binding in bindings)
            {
                if (binding == null || binding.cue != cue) continue;
                if (binding.animator != null && !string.IsNullOrWhiteSpace(binding.animatorTrigger))
                    binding.animator.SetTrigger(binding.animatorTrigger);
                if (binding.timeline != null)
                {
                    StopTimeline();
                    activeTimeline = binding.timeline;
                    activeCue = cue;
                    activeTimeline.stopped += OnTimelineStopped;
                    activeTimeline.time = 0d;
                    activeTimeline.Play();
                }
                return;
            }
        }
        private void OnTimelineStopped(PlayableDirector director)
        {
            string cue = activeCue;
            director.stopped -= OnTimelineStopped;
            activeTimeline = null;
            activeCue = null;
            if (player != null) player.CompleteCue(cue);
        }
        // Animation Event or UnityEvent entry. Put this component on the Animator object when using animation events.
        public void CompleteCue(string cue) { if (player != null) player.CompleteCue(cue); }
        private void OnFinished(bool completed) => StopTimeline();
        private void StopTimeline()
        {
            if (activeTimeline != null)
            {
                activeTimeline.stopped -= OnTimelineStopped;
                activeTimeline.Stop();
            }
            activeTimeline = null;
            activeCue = null;
        }
        private void OnDisable()
        {
            if (player != null)
            {
                player.CueRequested -= Play;
                player.Finished -= OnFinished;
                if (activeTimeline != null && player.IsPlaying) player.Cancel();
            }
            StopTimeline();
        }
    }
}
