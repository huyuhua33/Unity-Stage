using System.Linq;
using UnityEngine;

namespace OverMyDeadBody
{
    // Compatibility adapter for older assets. New scenes use RoomCameraController.
    [AddComponentMenu("")]
    public sealed class Day3RoomCamera : RoomCameraController
    {
        [SerializeField] private Day3Room[] rooms;
        public Day3Room CurrentRoom => CurrentRoomIndex >= 0 && CurrentRoomIndex < rooms.Length ? rooms[CurrentRoomIndex] : null;

        protected override void Awake()
        {
            base.Awake();
            Configure(Target, rooms.Where(r => r != null).Select(r => new RoomFrame(r.id, r.transform,
                new Rect(Vector2.zero, Day3Room.Size), r.at)).ToArray());
        }
    }
}
