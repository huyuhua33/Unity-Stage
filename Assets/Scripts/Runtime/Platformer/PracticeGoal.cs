using UnityEngine;
using UnityEngine.Events;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class PracticeGoal : MonoBehaviour
    {
        [SerializeField] private UnityEvent onReached = new();

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent<PlatformerMotor>(out _))
                onReached.Invoke();
        }
    }
}
