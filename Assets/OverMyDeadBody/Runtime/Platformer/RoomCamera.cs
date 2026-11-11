using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(Camera))]
    public sealed class RoomCamera : MonoBehaviour
    {
        [SerializeField] private Vector2 roomSize = new(20f, 11.25f);
        private Camera roomCamera;

        private void Awake() => roomCamera = GetComponent<Camera>();

        private void LateUpdate()
        {
            roomCamera.orthographicSize = 0.5f * Mathf.Max(roomSize.y, roomSize.x / roomCamera.aspect);
        }
    }
}
