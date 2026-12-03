using UnityEngine;

namespace OverMyDeadBody
{
    // 廖伯 (the station master, Jimmy's talk frames) in the Day5 story rooms: holds the first frame, loops the talk frames
    // while a dialogue plays and he is on screen.
    [RequireComponent(typeof(StageSpriteLoop))]
    public sealed class Day5StationMaster : MonoBehaviour
    {
        private StageSpriteLoop loop; private SpriteRenderer view; private NarrativePlayer player; private bool talking;

        private void Awake() { loop = GetComponent<StageSpriteLoop>(); view = GetComponent<SpriteRenderer>(); }
        private void OnEnable() { talking = false; loop.HoldFrame(0); }

        private void Update()
        {
            if (player == null) player = FindAnyObjectByType<NarrativePlayer>();
            bool now = player != null && player.IsPlaying && view.isVisible;
            if (now == talking) return;
            talking = now;
            if (now) loop.SetLoopPlaying(true); else loop.HoldFrame(0);
        }
    }
}
