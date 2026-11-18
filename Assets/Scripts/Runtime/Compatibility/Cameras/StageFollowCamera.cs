using UnityEngine;

namespace OverMyDeadBody
{
    // Compatibility adapter for older assets. New scenes use RoomCameraController.
    [AddComponentMenu("")]
    public sealed class StageFollowCamera : RoomCameraController
    {
        [SerializeField] private Vector2 levelMin;
        [SerializeField] private Vector2 levelMax;
        protected override void Awake()
        {
            base.Awake();
            Configure(Target, HorizontalFrames("Room", null, Rect.MinMaxRect(levelMin.x, levelMin.y, levelMax.x, levelMax.y)));
        }
    }
}
