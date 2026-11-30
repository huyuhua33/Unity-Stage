using System;
using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class StageSpriteLoop : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames = Array.Empty<Sprite>();
        [SerializeField, Min(1f)] private float framesPerSecond = 10f;
        [SerializeField] private bool playOnEnable = true;
        [SerializeField] private float[] frameDurations = Array.Empty<float>();

        private SpriteRenderer visual;
        private float elapsed;
        private int frame;
        private bool playing, looping;

        private void OnEnable()
        {
            if (visual == null || !playOnEnable)
                SetLoopPlaying(playOnEnable);
        }

        public void SetLoopPlaying(bool value) => Restart(value, loop: true);
        public void PlayOnce() => Restart(play: true, loop: false);

        private void Restart(bool play, bool loop)
        {
            if (visual == null)
                visual = GetComponent<SpriteRenderer>();

            looping = loop;
            playing = play && frames.Length > 1;
            elapsed = 0f;
            frame = 0;
            if (frames.Length > 0)
                visual.sprite = frames[0];
        }

        private void Update()
        {
            if (!playing)
                return;

            elapsed += Time.deltaTime;
            float duration = FrameDuration();
            while (elapsed >= duration)
            {
                elapsed -= duration;
                if (frame + 1 < frames.Length)
                    frame++;
                else if (looping)
                    frame = 0;
                else
                {
                    playing = false;
                    break;
                }
                duration = FrameDuration();
            }
            visual.sprite = frames[frame];
        }

        private float FrameDuration() => frame < frameDurations.Length && frameDurations[frame] > 0f
            ? frameDurations[frame]
            : 1f / Mathf.Max(1f, framesPerSecond);
    }
}
