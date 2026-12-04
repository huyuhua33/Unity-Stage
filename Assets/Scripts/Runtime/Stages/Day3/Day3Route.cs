using System;
using System.Collections.Generic;
using OverMyDeadBody.Abilities;
using UnityEngine;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(PlatformerMotor), typeof(LevelProgressController))]
    public sealed class Day3Route : MonoBehaviour
    {
        private const float RoomTransitionSeconds = 0.5f;

        [Serializable] public struct Room
        {
            public Day3Room data;
            public Transform spawn;
        }
        [SerializeField] private Room[] rooms = Array.Empty<Room>();
        [SerializeField] private RoomCameraController roomCamera;
        [SerializeField] private Text collectibles;
        private LevelProgressController progress;
        private PlatformerMotor motor;
        private CharacterAbilityController actor;
        private float transitionUntil;
        private Rect roomBounds;
        private readonly Collider2D[] entryOverlaps = new Collider2D[16];
        private readonly List<RaycastHit2D> exitFloorHits = new();
        private readonly ContactFilter2D solidFilter = new() { useTriggers = false };
        public string CurrentRoom { get; private set; }
        public Transform CurrentRoomSpawn { get; private set; }
        public int Caps { get; private set; }
        public int Deaths { get; private set; }
        private void Awake()
        {
            progress = GetComponent<LevelProgressController>();
            motor = GetComponent<PlatformerMotor>();
            actor = GetComponent<CharacterAbilityController>();
        }
        private int totalCaps;
        private void OnEnable() => progress.FlightPositionUpdated += UpdateFlightRoom;
        private void OnDisable() => progress.FlightPositionUpdated -= UpdateFlightRoom;

        private void Start()
        {
            foreach (Room room in rooms)
            {
                totalCaps += room.data.GetComponentsInChildren<Day3Collectible>(true).Length;
                foreach (var marker in room.data.GetComponentsInChildren<CheckpointMarker>(true))
                    marker.Bind(progress);
            }
            SetCurrent(rooms[0]);
        }

        private void FixedUpdate()
        {
            if (CurrentRoomSpawn == null || progress.IsDebugFlightActive || progress.IsCompleted)
                return;

            Vector2 position = motor.Position;
            float margin = Day3Room.TileSize;
            // A missed exit can leave the Runner standing in the room below, above the fall limit.
            if ((position.y < roomBounds.yMin && motor.IsGrounded) ||
                position.y > roomBounds.yMax + margin ||
                position.x < roomBounds.xMin - margin || position.x > roomBounds.xMax + margin)
                progress.ReceiveHazard(CharacterHazardKind.Fall);
        }

        internal int RoomCount => rooms.Length;
        internal int RoomIndex => Array.FindIndex(rooms, room => room.data.id == CurrentRoom);

        internal void JumpToRoom(int index)
        {
            transitionUntil = 0f;
            if (progress.IsDebugFlightActive) progress.EndGodMode(motor.Position);
            EnterRoom(rooms[index].data.id);
        }

        public void EnterRoom(string id)
        {
            if (progress.IsDebugFlightActive || Time.time < transitionUntil) return;
            if (string.IsNullOrEmpty(id)) { progress.Complete(); return; }
            foreach (Room room in rooms)
            {
                if (room.data.id != id) continue;
                EnterRoom(room);
                return;
            }
        }

        private void EnterRoom(Room room)
        {
            BeginRoomTransition();
            motor.Respawn(room.spawn.position);
            SetCurrent(room);
            ResetObjects(room);
            roomCamera.RequestCut();
        }

        public void TraverseRoom(string id, string side, bool cutCamera = false)
        {
            if (progress.IsDebugFlightActive) return;
            bool transitioning = Time.time < transitionUntil;
            if (string.IsNullOrEmpty(id))
            {
                if (!transitioning) progress.Complete();
                return;
            }
            Room source = Array.Find(rooms, r => r.data.id == CurrentRoom);
            Room target = Array.Find(rooms, r => r.data.id == id);
            if (target.data == null) return;
            Vector2Int difference = target.data.at - source.data.at;
            if (Mathf.Abs(difference.x) + Mathf.Abs(difference.y) != 1) { EnterRoom(id); return; }
            Vector2 destination = motor.Position;
            Vector2 origin = target.data.transform.position;
            float inset = 0.45f;
            if (side == "right") destination.x = origin.x + inset;
            else if (side == "left") destination.x = origin.x + Day3Room.Size.x - inset;
            else if (side == "top") destination.y = origin.y + 0.9f;
            else destination.y = origin.y + Day3Room.Size.y - 0.9f;
            var shape = GetComponent<BoxCollider2D>();
            bool returning = side == "left" && difference == Vector2Int.left &&
                target.data.exits.Exists(exit => exit.side == "right" && exit.target == source.data.id);
            bool returningThroughGate = returning && target.data.keepExitGatesOpenOnReturn;
            if (transitioning)
            {
                // A reciprocal horizontal exit can be reached again before contact grace ends.
                // Require outward motion so arriving inside the far trigger does not send the runner back.
                float horizontalSpeed = motor.Velocity.x;
                bool crossingRight = side == "right" && difference == Vector2Int.right && horizontalSpeed > 0f &&
                    target.data.exits.Exists(exit => exit.side == "left" && exit.target == source.data.id);
                if (!crossingRight && !(returning && horizontalSpeed < 0f)) return;
            }
            // Forward video cuts keep their authored entry if the two rooms do not line up.
            if (!returning && !IsEntryClear(shape, destination)) { EnterRoom(target); return; }

            Vector2 velocity = motor.Velocity;
            if (side == "top") velocity.y = Mathf.Max(velocity.y, 10.3125f);
            actor.ResetRuntime();
            if (returning)
            {
                // Check the exit against the terrain and mechanisms that will be active on arrival.
                ResetObjects(target, keepExitGatesOpen: returningThroughGate);
                Physics2D.SyncTransforms();
                if (!IsEntryClear(shape, destination))
                {
                    destination = FindExitLanding(target, shape, destination) ?? (Vector2)target.spawn.position;
                    velocity.y = 0f;
                }
            }

            BeginRoomTransition();
            motor.Relocate(destination);
            GetComponent<Rigidbody2D>().linearVelocity = velocity;
            SetCurrent(target);
            if (!returning) ResetObjects(target);
            if (cutCamera) roomCamera.RequestCut();
        }

        private void BeginRoomTransition()
        {
            transitionUntil = Time.time + RoomTransitionSeconds;
            progress.SetContactHazardGraceUntil(transitionUntil);
        }

        private bool IsEntryClear(BoxCollider2D shape, Vector2 destination) =>
            IsClear(destination + shape.offset, shape.size - Vector2.one * 0.04f);

        private bool IsClear(Vector2 center, Vector2 size)
        {
            int count = Physics2D.OverlapBox(center, size, 0f, solidFilter, entryOverlaps);
            for (int i = 0; i < count; i++)
                if (!entryOverlaps[i].transform.IsChildOf(transform)) return false;
            return count < entryOverlaps.Length;
        }

        private Vector2? FindExitLanding(Room room, BoxCollider2D shape, Vector2 entry)
        {
            Transform roomRoot = room.data.transform;
            float ceiling = roomRoot.position.y + Day3Room.Size.y;
            float edgeProbeX = roomRoot.position.x + Day3Room.Size.x - 0.1f;
            Vector2 edgeProbeSize = new(0.12f, shape.size.y - 0.04f);
            // The exit can have a closed gate next to a stretch without a stable floor.
            const int searchSteps = 18;
            const float stepSize = Day3Room.TileSize * 0.5f;
            const float clearance = 0.03f;
            for (int step = 0; step <= searchSteps; step++)
            {
                float x = entry.x - step * stepSize;
                Physics2D.Raycast(new Vector2(x, ceiling), Vector2.down, solidFilter, exitFloorHits, Day3Room.Size.y);
                Vector2? best = null;
                float closest = float.PositiveInfinity;
                foreach (RaycastHit2D floor in exitFloorHits)
                {
                    if (floor.normal.y < 0.5f || !floor.collider.transform.IsChildOf(roomRoot)) continue;
                    float y = floor.point.y + shape.size.y * 0.5f - shape.offset.y + clearance;
                    float distance = Mathf.Abs(y - entry.y);
                    if (y + shape.offset.y + shape.size.y * 0.5f > ceiling || distance >= closest) continue;
                    Vector2 candidate = new(x, y);
                    // An inward search can also see floors on other storeys behind a sealed edge.
                    if (!IsClear(new Vector2(edgeProbeX, y + shape.offset.y), edgeProbeSize)) continue;
                    if (!IsEntryClear(shape, candidate)) continue;
                    if (HasMovingFloor(x, floor.point.y, shape.size.x)) continue;
                    best = candidate;
                    closest = distance;
                }
                if (best.HasValue) return best;
            }
            return null;
        }

        private bool HasMovingFloor(float x, float floorY, float width)
        {
            int count = Physics2D.OverlapBox(new Vector2(x, floorY - 0.02f),
                new Vector2(width, 0.05f), 0f, solidFilter, entryOverlaps);
            for (int i = 0; i < count; i++)
                if (entryOverlaps[i].TryGetComponent<IPlatformSurface>(out _)) return true;
            return false;
        }
        private void UpdateFlightRoom(Vector2 position)
        {
            if (roomBounds.Contains(position)) return;

            foreach (Room room in rooms)
            {
                if (!new Rect(room.data.transform.position, Day3Room.Size).Contains(position)) continue;
                SetCurrent(room);
                ResetObjects(room);
                return;
            }
        }

        private void SetCurrent(Room room)
        {
            CurrentRoom = room.data.id;
            CurrentRoomSpawn = room.spawn;
            roomBounds = new Rect(room.data.transform.position, Day3Room.Size);
            progress.SetRoomCheckpoint(room.spawn, room.data.DisplayName,
                room.data.transform.position.y, room.data.transform, room.data.id.TrimStart('L'));
            RefreshHud();
        }

        // Autopilot replays a room from its start, as the web build does: objects back to where they began.
        public void RestartRoomObjects()
        {
            actor.ResetRuntime();
            foreach (Room room in rooms)
            {
                if (room.data.id != CurrentRoom) continue;
                ResetBottles(room);
                ResetObjects(room);
                break;
            }
        }
        public void CollectCap()
        {
            Caps++;
            RefreshHud();
            Day3Sfx.Play("cap");
        }
        public void ResetCurrentRoom()
        {
            Deaths++;
            transitionUntil = 0f;
            Transform checkpoint = progress.Checkpoint;
            // The checkpoint belongs to a room even if the motor settles below its transform.
            foreach (Room room in rooms)
            {
                if (checkpoint == null || !checkpoint.IsChildOf(room.data.transform)) continue;
                if (room.data.id != CurrentRoom)
                    SetCurrent(room);
                break;
            }
            foreach (Room room in rooms)
            {
                ResetBottles(room);
                if (room.data.id == CurrentRoom) ResetObjects(room);
            }
            RefreshHud();
        }
        private static void ResetBottles(Room room)
        {
            foreach (var bottle in room.data.GetComponentsInChildren<Day3AnchorBottle>(true)) bottle.ResetBottle();
        }
        private static void ResetObjects(Room room, bool keepExitGatesOpen = false)
        {
            foreach (var box in room.data.GetComponentsInChildren<StageBreakaway>(true)) box.ResetObstacle();
            foreach (var sofa in room.data.GetComponentsInChildren<Day3Bounce>(true)) sofa.ResetVisual();
            foreach (var shuttle in room.data.GetComponentsInChildren<ShuttlePlatform2D>(true)) shuttle.ResetShuttle();
            foreach (var patrol in room.data.GetComponentsInChildren<Day3Patrol>(true)) patrol.ResetPatrol();
            foreach (var faller in room.data.GetComponentsInChildren<Day3Faller>(true)) faller.ResetFaller();
            foreach (var cap in room.data.GetComponentsInChildren<Day3Collectible>(true)) cap.ResetPending();
            foreach (var shutter in room.data.GetComponentsInChildren<Day3Shutter>(true)) shutter.ResetShutter();
            foreach (var bin in room.data.GetComponentsInChildren<Day5Bin>(true)) bin.ResetBin();
            foreach (var train in room.data.GetComponentsInChildren<Day5Train>(true)) train.ResetTrain();
            foreach (var circuit in room.data.GetComponentsInChildren<Day3Circuit>(true)) circuit.ResetCircuit(keepExitGatesOpen);
        }
        private void RefreshHud()
        {
            if (collectibles != null) collectibles.text = $"◇ {Caps} / {totalCaps}     重試 {Deaths}";
        }
    }
}
