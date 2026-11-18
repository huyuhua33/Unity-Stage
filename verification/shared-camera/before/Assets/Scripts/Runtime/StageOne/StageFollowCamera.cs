using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(Camera))]
    public sealed class StageFollowCamera : MonoBehaviour, ILevelBounds
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 levelMin;
        [SerializeField] private Vector2 levelMax;
        [SerializeField, Min(0.1f)] private float smoothTime = 0.18f;
        [SerializeField, Min(0f)] private float forwardFraming = 1.35f;

        private Camera stageCamera;
        private float followVelocity;

        private void Awake() => stageCamera = GetComponent<Camera>();

        public Vector2 ClampToLevel(Vector2 position, Vector2 padding)
        {
            return new Vector2(
                Mathf.Clamp(position.x, levelMin.x + padding.x, levelMax.x - padding.x),
                Mathf.Clamp(position.y, levelMin.y + padding.y, levelMax.y - padding.y));
        }

        private void LateUpdate()
        {
            float halfHeight = (levelMax.y - levelMin.y) * 0.5f;
            float centerY = (levelMin.y + levelMax.y) * 0.5f;
            stageCamera.orthographicSize = halfHeight;
            float halfWidth = halfHeight * stageCamera.aspect;
            float minX = levelMin.x + halfWidth;
            float maxX = levelMax.x - halfWidth;
            float desired = minX < maxX
                ? Mathf.Clamp(target.position.x + forwardFraming, minX, maxX)
                : (levelMin.x + levelMax.x) * 0.5f;
            float x = minX < maxX ? Mathf.Clamp(transform.position.x, minX, maxX) : desired;
            if (Mathf.Abs(desired - x) >= halfWidth)
            {
                x = desired;
                followVelocity = 0f;
            }
            else
            {
                x = Mathf.SmoothDamp(x, desired, ref followVelocity, smoothTime);
            }

            transform.position = new Vector3(x, centerY, transform.position.z);
        }
    }
}
