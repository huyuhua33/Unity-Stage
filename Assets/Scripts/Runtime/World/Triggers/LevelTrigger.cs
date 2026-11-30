using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    [MovedFrom(true, "OverMyDeadBody", "Assembly-CSharp", "StageOneZone")]
    public sealed class LevelTrigger : MonoBehaviour
    {
        public enum Kind { Hazard, Checkpoint, Exit }

        [SerializeField] private Kind kind;
        [SerializeField] private CharacterHazardKind hazard;
        [SerializeField, Tooltip("Highlight this obstacle with a matching danger outline.")]
        private bool showHazardOutline;
        [SerializeField, Range(0.01f, 1f), Tooltip("Right edge of the outlined artwork in sprite UVs. Crop attached effects such as a flashlight beam.")]
        private float outlineSpriteEnd = 1f;
        [SerializeField, Range(0.1f, 2f), Tooltip("Speed of the lava current and frequency of bubbles.")]
        private float outlineFlowSpeed = 1f;
        [SerializeField] private Transform spawn;
        [SerializeField, Tooltip("Use the active room's checkpoint policy instead of the level's numbered sequence.")]
        private bool roomCheckpoint;
        [SerializeField, Min(1)] private int checkpointOrder = 1;
        [SerializeField] private string nextObjective;

        public Transform CheckpointSpawn => spawn;

        private void Start()
        {
            if (kind != Kind.Hazard || !showHazardOutline) return;
            HazardOutline.Attach(this, GetComponent<Collider2D>(), spriteEnd: outlineSpriteEnd, flowSpeed: outlineFlowSpeed);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            Rigidbody2D body = other.attachedRigidbody;
            if (body == null || !body.TryGetComponent(out LevelProgressController progress))
                return;

            switch (kind)
            {
                case Kind.Hazard:
                    progress.ReceiveHazard(hazard);
                    break;
                case Kind.Checkpoint:
                    ActivateCheckpoint(progress);
                    break;
                case Kind.Exit:
                    progress.Complete();
                    break;
            }
        }

        internal void ActivateCheckpoint(LevelProgressController progress)
        {
            if (!isActiveAndEnabled || kind != Kind.Checkpoint) return;
            if (roomCheckpoint)
                progress.ActivateRoomCheckpoint(spawn);
            else
                progress.SetCheckpoint(checkpointOrder, spawn, nextObjective);
        }

        // A restored/powered obstacle must also catch an actor already inside its area.
        private void OnTriggerStay2D(Collider2D other)
        {
            if (kind == Kind.Hazard) OnTriggerEnter2D(other);
        }
    }
}
