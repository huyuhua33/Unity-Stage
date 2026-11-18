using UnityEngine;

namespace OverMyDeadBody
{
    // Compatibility adapter for older assets. New scenes use RoomCameraController.
    [AddComponentMenu("")]
    public sealed class RoomCamera : RoomCameraController
    {
        [SerializeField] private Vector2 roomSize = new(20f, 11.25f);
        protected override void Awake()
        {
            base.Awake();
            ConfigureFixedFrame(transform.position, roomSize);
        }
    }
}
