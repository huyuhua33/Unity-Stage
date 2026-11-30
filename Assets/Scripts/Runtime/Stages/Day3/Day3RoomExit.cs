using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class Day3RoomExit : MonoBehaviour
    {
        [SerializeField] private string targetRoom;
        [SerializeField] private string fromRoom;
        [SerializeField] private string side;
        [SerializeField] private bool cutCamera;
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent<Day3Route>(out var route)) return;
            if (route.CurrentRoom != fromRoom) return;
            route.TraverseRoom(targetRoom, side, cutCamera);
        }
    }
}
