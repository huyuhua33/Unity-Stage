using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(Animator), typeof(BoxCollider2D))]
    public sealed class NpcProximityAnimation : MonoBehaviour
    {
        private static readonly int Approach = Animator.StringToHash("Approach");
        private bool triggered;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (triggered || other.attachedRigidbody == null ||
                !other.attachedRigidbody.TryGetComponent<PlatformerMotor>(out _))
                return;

            triggered = true;
            GetComponent<Animator>().SetTrigger(Approach);
        }
    }
}
