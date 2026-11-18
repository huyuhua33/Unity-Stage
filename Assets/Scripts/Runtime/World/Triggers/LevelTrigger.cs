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
        [SerializeField] private Transform spawn;
        [SerializeField, Min(1)] private int checkpointOrder = 1;
        [SerializeField] private string nextObjective;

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
                    progress.SetCheckpoint(checkpointOrder, spawn, nextObjective);
                    break;
                case Kind.Exit:
                    progress.Complete();
                    break;
            }
        }

        // A restored/powered obstacle must also catch an actor already inside its area.
        private void OnTriggerStay2D(Collider2D other)
        {
            if (kind == Kind.Hazard) OnTriggerEnter2D(other);
        }
    }
}
