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
        [SerializeField, Tooltip("Blink the danger outline on and off; the obstacle stays visible.")]
        private bool pulseHazardOutline;
        [SerializeField] private Transform spawn;
        [SerializeField, Min(1)] private int checkpointOrder = 1;
        [SerializeField] private string nextObjective;

        private void Start()
        {
            if (kind != Kind.Hazard || !showHazardOutline) return;
            Color family = hazard == CharacterHazardKind.Electricity
                ? new Color(1f, 0.76f, 0.25f) : new Color(0.52f, 0.65f, 1f);
            HazardOutline.Attach(this, GetComponent<Collider2D>(), family,
                followHitbox: hazard == CharacterHazardKind.Electricity, pulse: pulseHazardOutline);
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
