using UnityEngine;

namespace OverMyDeadBody
{
    public sealed class NarrativeContactCaption : MonoBehaviour
    {
        [SerializeField] private NarrativeCaption caption;
        [SerializeField] private NarrativeSequence sequence;
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent<PlatformerMotor>(out _) && caption != null)
                caption.Show(sequence);
        }
    }
}
