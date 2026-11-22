using System;
using UnityEngine;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(PlatformerMotor), typeof(LevelProgressController))]
    public sealed class Day3Route : MonoBehaviour
    {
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
        private float transitionUntil;
        public string CurrentRoom { get; private set; }
        public int Caps { get; private set; }
        public int Deaths { get; private set; }
        private void Awake()
        {
            progress = GetComponent<LevelProgressController>();
            motor = GetComponent<PlatformerMotor>();
        }
        private int totalCaps;
        private void Start() { foreach (Room room in rooms) totalCaps += room.data.GetComponentsInChildren<Day3Collectible>(true).Length; SetCurrent(rooms[0]); }
        public void EnterRoom(string id)
        {
            if (Time.time < transitionUntil) return;
            if (string.IsNullOrEmpty(id)) { progress.Complete(); return; }
            foreach (Room room in rooms)
            {
                if (room.data.id != id) continue;
                transitionUntil = Time.time + 0.5f;
                GetComponent<Day3BodyController>().ResetBodies();
                motor.Respawn(room.spawn.position);
                SetCurrent(room);
                ResetObjects(room);
                roomCamera.RequestCut();
                return;
            }
        }
        public void TraverseRoom(string id, string side)
        {
            if (Time.time < transitionUntil) return;
            if (string.IsNullOrEmpty(id)) { progress.Complete(); return; }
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
            var filter = new ContactFilter2D { useTriggers = false };
            var overlaps = new Collider2D[16];
            int count = Physics2D.OverlapBox(destination + shape.offset, shape.size - Vector2.one * 0.04f, 0f, filter, overlaps);
            // Some video cuts join rooms at different heights. Use their authored spawn in that case.
            for (int i = 0; i < count; i++)
                if (!overlaps[i].transform.IsChildOf(transform)) { EnterRoom(id); return; }
            transitionUntil = Time.time + 0.5f;
            Vector2 velocity = motor.Velocity;
            if (side == "top") velocity.y = Mathf.Max(velocity.y, 10.3125f);
            GetComponent<Day3BodyController>().ResetBodies();
            GetComponent<Abilities.CharacterAbilityController>().ResetRuntime();
            motor.Relocate(destination);
            GetComponent<Rigidbody2D>().linearVelocity = velocity;
            SetCurrent(target);
            ResetObjects(target);
        }
        private void SetCurrent(Room room)
        {
            CurrentRoom = room.data.id;
            progress.SetRoomCheckpoint(room.spawn, room.data.id.Replace("L", "") + "　" + room.data.roomName);
            RefreshHud();
        }
        // P (autopilot) replays a room from its start, as the web build does: objects back to where they began.
        public void RestartRoomObjects()
        {
            GetComponent<Day3BodyController>().ResetBodies();
            GetComponent<Abilities.CharacterAbilityController>().ResetRuntime();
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
            foreach (Room room in rooms)
            {
                if (Vector2.Distance(motor.Position, room.spawn.position) < 0.1f) { SetCurrent(room); break; }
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
        private static void ResetObjects(Room room)
        {
            foreach (var box in room.data.GetComponentsInChildren<StageBreakaway>(true)) box.ResetObstacle();
            foreach (var shuttle in room.data.GetComponentsInChildren<ShuttlePlatform2D>(true)) shuttle.ResetShuttle();
            foreach (var patrol in room.data.GetComponentsInChildren<Day3Patrol>(true)) patrol.ResetPatrol();
            foreach (var faller in room.data.GetComponentsInChildren<Day3Faller>(true)) faller.ResetFaller();
            foreach (var cap in room.data.GetComponentsInChildren<Day3Collectible>(true)) cap.ResetPending();
            foreach (var shutter in room.data.GetComponentsInChildren<Day3Shutter>(true)) shutter.ResetShutter();
            foreach (var circuit in room.data.GetComponentsInChildren<Day3Circuit>(true)) circuit.ResetCircuit();
        }
        private void RefreshHud()
        {
            if (collectibles != null) collectibles.text = $"◇ {Caps} / {totalCaps}     重試 {Deaths}";
        }
    }
}
