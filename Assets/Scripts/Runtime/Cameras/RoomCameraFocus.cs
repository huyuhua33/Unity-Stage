using UnityEngine;

namespace OverMyDeadBody
{
    internal sealed class RoomCameraFocus
    {
        internal const float DefaultDuration = 0.65f;
        internal const float DefaultScale = 0.56f;

        private readonly RoomCameraController roomCamera;
        private readonly Camera camera;
        private readonly Transform target;
        private readonly float focusSeconds, focusScale, returnSeconds;
        private Vector3 originalPosition, returnPosition;
        private float originalSize, returnSize, startedAt;
        private bool roomCameraWasEnabled, returning;

        internal RoomCameraFocus(RoomCameraController roomCamera, Transform target,
            float focusSeconds = DefaultDuration, float focusScale = DefaultScale, float returnSeconds = DefaultDuration)
        {
            this.roomCamera = roomCamera;
            this.target = target;
            this.focusSeconds = focusSeconds;
            this.focusScale = focusScale;
            this.returnSeconds = returnSeconds;
            camera = roomCamera.GetComponent<Camera>();
        }

        internal bool IsActive { get; private set; }

        internal void Begin()
        {
            if (IsActive) return;
            originalPosition = camera.transform.position;
            originalSize = camera.orthographicSize;
            roomCameraWasEnabled = roomCamera.enabled;
            roomCamera.enabled = false;
            startedAt = Time.unscaledTime;
            IsActive = true;
        }

        internal void BeginReturn()
        {
            returnPosition = camera.transform.position;
            returnSize = camera.orthographicSize;
            startedAt = Time.unscaledTime;
            returning = true;
        }

        internal void Update()
        {
            if (!IsActive || camera == null) return;
            float elapsed = Time.unscaledTime - startedAt;
            if (returning)
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / returnSeconds);
                camera.transform.position = Vector3.Lerp(returnPosition, originalPosition, t);
                camera.orthographicSize = Mathf.Lerp(returnSize, originalSize, t);
                return;
            }
            if (target == null) return;
            float focus = Mathf.SmoothStep(0f, 1f, elapsed / focusSeconds);
            Vector3 point = target.position + Vector3.up * 0.35f;
            point.z = originalPosition.z;
            Rect frame = roomCamera.CurrentRoomBounds;
            float halfHeight = originalSize * focusScale;
            float halfWidth = halfHeight * camera.aspect;
            if (frame.width >= halfWidth * 2f) point.x = Mathf.Clamp(point.x, frame.xMin + halfWidth, frame.xMax - halfWidth);
            if (frame.height >= halfHeight * 2f) point.y = Mathf.Clamp(point.y, frame.yMin + halfHeight, frame.yMax - halfHeight);
            camera.transform.position = Vector3.Lerp(originalPosition, point, focus);
            camera.orthographicSize = Mathf.Lerp(originalSize, halfHeight, focus);
        }

        internal void Restore()
        {
            if (!IsActive) return;
            IsActive = returning = false;
            if (camera != null)
            {
                camera.transform.position = originalPosition;
                camera.orthographicSize = originalSize;
            }
            if (roomCamera != null)
            {
                roomCamera.enabled = roomCameraWasEnabled;
                roomCamera.RequestCut();
            }
        }
    }
}
