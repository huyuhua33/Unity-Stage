using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class StageOneZone : MonoBehaviour
    {
        public enum Kind { Hazard, Checkpoint, Exit }

        [SerializeField] private Kind kind;
        [SerializeField] private Transform spawn;
        [SerializeField, Min(1)] private int checkpointOrder = 1;
        [SerializeField] private string nextObjective;

        private void OnTriggerEnter2D(Collider2D other)
        {
            Rigidbody2D body = other.attachedRigidbody;
            if (body == null || !body.TryGetComponent(out StageOneProgress progress))
                return;

            switch (kind)
            {
                case Kind.Hazard:
                    progress.Respawn();
                    break;
                case Kind.Checkpoint:
                    progress.SetCheckpoint(checkpointOrder, spawn, nextObjective);
                    break;
                case Kind.Exit:
                    progress.Complete();
                    break;
            }
        }
    }
}
