using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(LevelTrigger))]
    public sealed class CheckpointMarker : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer indicator;
        [SerializeField] private GameObject recordedMark;
        [SerializeField] private Color readyColor = new(0.73f, 0.56f, 0.31f);
        [SerializeField] private Color recordedColor = new(0.30f, 0.90f, 0.86f);

        private LevelProgressController progress;
        private LevelTrigger trigger;

        public void Bind(LevelProgressController levelProgress)
        {
            if (progress != null)
                progress.CheckpointChanged -= ShowCheckpoint;
            progress = levelProgress;
            if (isActiveAndEnabled)
                Listen();
        }

        private void OnEnable() => Listen();

        private void Listen()
        {
            if (progress == null)
                return;

            trigger = GetComponent<LevelTrigger>();
            progress.CheckpointChanged += ShowCheckpoint;
            ShowCheckpoint(progress.Checkpoint);
        }

        private void OnDisable()
        {
            if (progress != null)
                progress.CheckpointChanged -= ShowCheckpoint;
        }

        private void ShowCheckpoint(Transform checkpoint)
        {
            bool recorded = checkpoint != null && checkpoint == trigger.CheckpointSpawn;
            if (indicator != null)
                indicator.color = recorded ? recordedColor : readyColor;
            if (recordedMark != null)
                recordedMark.SetActive(recorded);
        }
    }
}
