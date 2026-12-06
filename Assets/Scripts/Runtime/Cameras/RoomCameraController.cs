using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace OverMyDeadBody
{
    /// <summary>Shared room framing and transitions, based on the Day 3 camera.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public class RoomCameraController : MonoBehaviour, ILevelBounds
    {
        [Serializable]
        public struct RoomFrame
        {
            public string name;
            [Tooltip("Optional room or level root. Bounds are local to this transform.")]
            public Transform anchor;
            public Rect bounds;
            [Tooltip("Adjacent grid cells pan; non-neighbouring cells cut.")]
            public Vector2Int cell;

            public RoomFrame(string name, Transform anchor, Rect bounds, Vector2Int cell)
            {
                this.name = name;
                this.anchor = anchor;
                this.bounds = bounds;
                this.cell = cell;
            }

            public Rect WorldBounds
            {
                get
                {
                    if (anchor == null) return bounds;
                    Vector2 a = anchor.TransformPoint(bounds.min);
                    Vector2 b = anchor.TransformPoint(new Vector2(bounds.xMax, bounds.yMin));
                    Vector2 c = anchor.TransformPoint(bounds.max);
                    Vector2 d = anchor.TransformPoint(new Vector2(bounds.xMin, bounds.yMax));
                    Vector2 min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
                    Vector2 max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
                    return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                }
            }
        }

        [SerializeField, Tooltip("Leave empty for a fixed camera using the first frame.")]
        private Transform target;
        [SerializeField] private RoomFrame[] frames = Array.Empty<RoomFrame>();
        [SerializeField, Min(0f)] private float panSeconds = 0.35f;
        [SerializeField] private Ease panEase = Ease.OutQuad;

        private Camera roomCamera;
        private PlatformerMotor targetMotor;
        private Rect levelBounds;
        private Tween pan;
        private bool cutRequested = true;
        private bool focusActive;
        private int currentRoomIndex = -1;
        private readonly HashSet<int> heardRooms = new();

        public Transform Target => target;
        public int RoomCount => frames.Length;
        internal Rect FrameBounds(int index) => frames[index].WorldBounds;
        public int CurrentRoomIndex => currentRoomIndex;
        public Rect LevelBounds => levelBounds;
        public Rect CurrentRoomBounds => currentRoomIndex >= 0 ? frames[currentRoomIndex].WorldBounds : levelBounds;
        public bool IsTransitioning => pan != null && pan.IsActive() && pan.IsPlaying();
        internal bool FitsRoomViewport { get; private set; }

        protected virtual void Awake()
        {
            roomCamera = GetComponent<Camera>();
            RefreshRooms();
        }

        protected virtual void OnEnable()
        {
            BindTarget();
            RequestCut();
        }

        protected virtual void OnDisable()
        {
            UnbindTarget();
            StopPan();
            ResetViewport();
        }

        private void OnDestroy() => StopPan();

        public void Configure(Transform followTarget, RoomFrame[] rooms)
        {
            UnbindTarget();
            target = followTarget;
            frames = rooms ?? Array.Empty<RoomFrame>();
            heardRooms.Clear();
            RefreshRooms();
            if (isActiveAndEnabled) BindTarget();
        }

        public void ConfigureFixedFrame(Vector2 center, Vector2 size)
        {
            Configure(null, new[] { new RoomFrame("Fixed Frame", null, new Rect(center - size * 0.5f, size), Vector2Int.zero) });
        }

        public void RefreshRooms()
        {
            StopPan();
            if (frames.Length == 0) ResetViewport();
            currentRoomIndex = -1;
            cutRequested = true;
            bool first = true;
            foreach (RoomFrame frame in frames)
            {
                Rect room = frame.WorldBounds;
                if (room.width <= 0f || room.height <= 0f) continue;
                levelBounds = first ? room : Rect.MinMaxRect(Mathf.Min(levelBounds.xMin, room.xMin), Mathf.Min(levelBounds.yMin, room.yMin),
                    Mathf.Max(levelBounds.xMax, room.xMax), Mathf.Max(levelBounds.yMax, room.yMax));
                first = false;
            }
            if (first) levelBounds = new Rect((Vector2)transform.position - Vector2.one * 0.5f, Vector2.one);
        }

        private void BindTarget()
        {
            if (target == null || targetMotor != null) return;
            targetMotor = target.GetComponent<PlatformerMotor>();
            if (targetMotor != null) targetMotor.Respawned += RequestCut;
        }

        private void UnbindTarget()
        {
            if (targetMotor != null) targetMotor.Respawned -= RequestCut;
            targetMotor = null;
        }

        // Respawned is raised before the motor moves; LateUpdate cuts after it moves.
        public void RequestCut() => cutRequested = true;

        internal void SetFocusActive(bool active)
        {
            focusActive = active;
            if (active) StopPan();
            else RequestCut();
        }

        protected virtual void LateUpdate()
        {
            if (frames.Length == 0) return;
            if (roomCamera == null) roomCamera = GetComponent<Camera>();
            // Room selection uses the physics position so interpolation cannot
            // delay a respawn cut or consume it while still in the previous room.
            int next = currentRoomIndex;
            if (!focusActive || next < 0)
                next = target == null ? 0 : RoomAt(targetMotor != null ? targetMotor.Position : (Vector2)target.position);
            if (next < 0) next = currentRoomIndex;
            if (next < 0) return;

            Rect room = frames[next].WorldBounds;
            FitViewport(room.size);
            if (focusActive) return;
            if (roomCamera.orthographic)
                roomCamera.orthographicSize = FitsRoomViewport ? room.height * 0.5f : OrthographicSize(room.size, roomCamera.aspect);
            if (next == currentRoomIndex && !cutRequested) return;

            bool neighbours = currentRoomIndex >= 0 &&
                Mathf.Abs(frames[next].cell.x - frames[currentRoomIndex].cell.x) + Mathf.Abs(frames[next].cell.y - frames[currentRoomIndex].cell.y) == 1;
            bool cut = cutRequested || currentRoomIndex < 0 || !neighbours || panSeconds <= 0f;
            bool entered = next != currentRoomIndex;
            currentRoomIndex = next;
            cutRequested = false;
            if (entered && frames.Length > 1 && heardRooms.Add(next)) GameSfx.Play("room");
            StopPan();
            Vector3 destination = new Vector3(room.center.x, room.center.y, transform.position.z);
            if (cut) transform.position = destination;
            else pan = transform.DOMove(destination, panSeconds).SetEase(panEase).SetLink(gameObject);
        }

        private void FitViewport(Vector2 roomSize)
        {
            if (target == null || !roomCamera.orthographic || roomCamera.targetTexture != null ||
                roomSize.x <= 0f || roomSize.y <= 0f || Screen.width <= 0 || Screen.height <= 0)
            {
                ResetViewport();
                return;
            }

            float roomAspect = roomSize.x / roomSize.y;
            Rect viewport = RoomViewport(roomAspect, (float)Screen.width / Screen.height);
            if (roomCamera.rect != viewport) roomCamera.rect = viewport;
            if (roomCamera.aspect != roomAspect) roomCamera.aspect = roomAspect;
            FitsRoomViewport = true;
        }

        private void ResetViewport()
        {
            if (!FitsRoomViewport) return;
            roomCamera.rect = new Rect(0f, 0f, 1f, 1f);
            roomCamera.ResetAspect();
            FitsRoomViewport = false;
        }

        private static Rect RoomViewport(float roomAspect, float screenAspect)
        {
            float width = Mathf.Min(1f, roomAspect / screenAspect);
            float height = Mathf.Min(1f, screenAspect / roomAspect);
            return new Rect((1f - width) * 0.5f, (1f - height) * 0.5f, width, height);
        }

        internal int RoomAt(Vector2 point)
        {
            for (int i = 0; i < frames.Length; i++)
                if (frames[i].WorldBounds.Contains(point)) return i;
            return -1;
        }

        private void StopPan()
        {
            pan?.Kill();
            pan = null;
        }

        public Vector2 ClampToLevel(Vector2 position, Vector2 padding)
        {
            Vector2 inset = Vector2.Min(Vector2.Max(padding, Vector2.zero), levelBounds.size * 0.5f);
            return new Vector2(Mathf.Clamp(position.x, levelBounds.xMin + inset.x, levelBounds.xMax - inset.x),
                Mathf.Clamp(position.y, levelBounds.yMin + inset.y, levelBounds.yMax - inset.y));
        }

        public static float OrthographicSize(Vector2 roomSize, float aspect) =>
            0.5f * Mathf.Max(roomSize.y, roomSize.x / Mathf.Max(aspect, 0.01f));

        public static RoomFrame[] HorizontalFrames(string name, Transform anchor, Rect bounds, float width = 20f)
        {
            int count = Mathf.Max(1, Mathf.CeilToInt(bounds.width / Mathf.Max(width, 0.01f)));
            var result = new RoomFrame[count];
            for (int i = 0; i < count; i++)
            {
                float x = bounds.xMin + i * width;
                result[i] = new RoomFrame(name + " " + (i + 1), anchor,
                    Rect.MinMaxRect(x, bounds.yMin, Mathf.Min(x + width, bounds.xMax), bounds.yMax), new Vector2Int(i, 0));
            }
            return result;
        }
    }
}
