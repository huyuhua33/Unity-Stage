using DG.Tweening;
using UnityEngine;

namespace OverMyDeadBody
{
    // Celeste-style camera: frames the room the target is in and pans when it crosses into a neighbour.
    [RequireComponent(typeof(Camera))]
    public sealed class Day3RoomCamera : MonoBehaviour, ILevelBounds
    {
        [SerializeField] private Transform target;
        [SerializeField] private Day3Room[] rooms;
        [SerializeField, Min(0f)] private float panSeconds = 0.35f;
        [SerializeField] private Ease panEase = Ease.OutQuad;

        private static readonly Vector2 RoomSize = Day3Room.Size;
        private Rect level;
        private Tween pan;

        public Day3Room CurrentRoom { get; private set; }

        private void Awake()
        {
            bool first = true;
            foreach (Day3Room room in rooms)
            {
                Rect rect = RectOf(room);
                level = first ? rect : Rect.MinMaxRect(Mathf.Min(level.xMin, rect.xMin), Mathf.Min(level.yMin, rect.yMin),
                    Mathf.Max(level.xMax, rect.xMax), Mathf.Max(level.yMax, rect.yMax));
                first = false;
            }
        }

        private void LateUpdate()
        {
            if (target == null)
                return;

            Day3Room room = RoomAt(target.position);
            if (room == null || room == CurrentRoom)
                return;

            // Neighbours pan; a respawn or restart into a distant room cuts.
            bool cut = CurrentRoom == null || Mathf.Abs(room.at.x - CurrentRoom.at.x) + Mathf.Abs(room.at.y - CurrentRoom.at.y) > 1;
            CurrentRoom = room;
            Vector2 centre = RectOf(room).center;
            Vector3 destination = new(centre.x, centre.y, transform.position.z);
            pan?.Kill();
            if (cut || panSeconds <= 0f)
                transform.position = destination;
            else
                pan = transform.DOMove(destination, panSeconds).SetEase(panEase).SetLink(gameObject);
        }

        public Vector2 ClampToLevel(Vector2 position, Vector2 padding) => new(
            Mathf.Clamp(position.x, level.xMin + padding.x, level.xMax - padding.x),
            Mathf.Clamp(position.y, level.yMin + padding.y, level.yMax - padding.y));

        private Day3Room RoomAt(Vector2 point)
        {
            foreach (Day3Room room in rooms)
                if (room != null && RectOf(room).Contains(point))
                    return room;
            return null;
        }

        private static Rect RectOf(Day3Room room) => new(room.transform.position, RoomSize);
    }
}
