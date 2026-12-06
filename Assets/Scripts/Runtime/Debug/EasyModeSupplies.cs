using System.Collections.Generic;
using OverMyDeadBody.Abilities;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace OverMyDeadBody
{
    // Easy Mode adds ordinary pickups next to the authored room checkpoints.
    internal sealed class EasyModeSupplies
    {
        private static readonly float[] Offsets =
            { 1.25f, -1.25f, 1.875f, -1.875f, 0.75f, -0.75f, 2.5f, -2.5f, 3.125f, -3.125f, 3.75f, -3.75f };
        private static readonly float[] AirHeights = { -0.52f, -0.15f, 0.25f, 0.65f };
        // The probe box above a candidate, wider than either bottle trigger.
        private static readonly Vector2 ReachSize = new(0.85f, 1.2f);
        private const float ReachLift = 0.05f, FloorProbe = 1.6f;
        private readonly Rect[] keepOut = new Rect[2];
        private readonly Dictionary<Transform, GameObject> supplies = new();
        private readonly Dictionary<int, Transform> streetSpawns = new();
        private readonly List<RaycastHit2D> floors = new();
        private readonly List<Collider2D> overlaps = new();
        private readonly ContactFilter2D solids = new() { useTriggers = false };
        private readonly ContactFilter2D nearby = new() { useTriggers = true };
        private GameStage stage;
        private CharacterAbilityController actor;
        private WorldStateFeedback worldFeedback;
        private PlatformerMotor motor;
        private LevelProgressController progress;
        private RoomCameraController camera;
        private Day3Route route;
        private Day2Narrative streetStory;
        private Day3Narrative warehouseStory;
        private EasyModePickupPrefabs prefabs;

        internal static bool Enabled { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMode() => Enabled = false;

        internal void Bind(string path, PlayerInput input)
        {
            Dispose();
            supplies.Clear();
            streetSpawns.Clear();
            streetStory = null;
            warehouseStory = null;
            GameStages.TryGetStage(path, out stage);
            motor = input != null ? input.GetComponent<PlatformerMotor>() : null;
            progress = input != null ? input.GetComponent<LevelProgressController>() : null;
            route = input != null ? input.GetComponent<Day3Route>() : null;
            camera = Camera.main != null ? Camera.main.GetComponent<RoomCameraController>() : null;
            if (stage >= GameStage.Day2 && input != null)
            {
                actor = input.GetComponent<CharacterAbilityController>();
                worldFeedback = Object.FindAnyObjectByType<WorldStateFeedback>();
                ApplyAssists(Enabled);
            }
            if (stage == GameStage.Day2 && motor != null)
            {
                motor.Respawned += ResetStreetSupplies;
                streetStory = Object.FindAnyObjectByType<Day2Narrative>();
            }
            else if (stage == GameStage.Day3)
                warehouseStory = Object.FindAnyObjectByType<Day3Narrative>();
        }

        internal void Dispose()
        {
            if (motor != null) motor.Respawned -= ResetStreetSupplies;
            ApplyAssists(false);
            actor = null;
            worldFeedback = null;
        }

        internal void SetEnabled(bool enabled)
        {
            if (Enabled == enabled) return;
            Enabled = enabled;
            if (Enabled) LeaderboardRun.Invalidate();
            ApplyAssists(Enabled);
            // Leave the objects in place for bottles already held or used as body anchors.
            foreach (GameObject supply in supplies.Values)
            {
                if (supply == null) continue;
                if (supply.TryGetComponent(out Day3Bottle streetBottle)) streetBottle.SetPickupAvailable(Enabled);
                if (supply.TryGetComponent(out Day3AnchorBottle anchorBottle)) anchorBottle.SetPickupAvailable(Enabled);
            }
        }

        private void ApplyAssists(bool enabled)
        {
            if (actor != null) actor.SetExtraBottleCapacity(enabled ? 1 : 0);
            if (worldFeedback != null) worldFeedback.ShowInactiveTerrain = enabled;
        }

        internal void Refresh()
        {
            if (!Enabled || motor == null || progress == null || progress.IsCompleted || stage < GameStage.Day2) return;
            if (prefabs == null) prefabs = Resources.Load<EasyModePickupPrefabs>("Easy Mode Pickups");
            if (prefabs == null) return;

            if (route == null)
            {
                if (stage == GameStage.Day2 && camera != null) RefreshStreetRoom();
                return;
            }

            Transform spawn = route.CurrentRoomSpawn;
            if (spawn == null || supplies.ContainsKey(spawn) || route.CurrentRoom.StartsWith("L4-S") ||
                (route.CurrentRoom == "L3-0" && warehouseStory != null && !warehouseStory.IntroFinished)) return;

            var room = spawn.GetComponentInParent<Day3Room>(true);
            if (room == null || !room.gameObject.activeInHierarchy) return;
            AddSupply(prefabs.Anchor, spawn, room.transform, new Rect(room.transform.position, Day3Room.Size));
        }

        private void RefreshStreetRoom()
        {
            if (streetSpawns.Count == 0)
            {
                streetSpawns[0] = progress.StartCheckpoint;
                foreach (LevelTrigger marker in Object.FindObjectsByType<LevelTrigger>())
                {
                    Transform checkpoint = marker.CheckpointSpawn;
                    if (checkpoint == null || checkpoint.gameObject.scene != motor.gameObject.scene) continue;
                    int section = camera.RoomAt(checkpoint.position);
                    if (section > 0) streetSpawns.TryAdd(section, checkpoint);
                }
            }
            int index = camera.RoomAt(motor.Position);
            if (!streetSpawns.TryGetValue(index, out var spawn) || spawn == null || supplies.ContainsKey(spawn) ||
                (index == 0 && streetStory != null && !streetStory.HasCompleted(Day2Narrative.BottleStory))) return;

            AddSupply(prefabs.Street, spawn, spawn.parent, camera.FrameBounds(index));
        }

        private void AddSupply(GameObject template, Transform spawn, Transform parent, Rect room)
        {
            if (template == null) return;
            Physics2D.SyncTransforms();
            // Jim has to walk to the supply: keep it off where he stands now and where the room respawns him.
            var shape = motor.GetComponent<Collider2D>();
            Bounds body = shape != null ? shape.bounds : new Bounds(motor.Position, Vector3.zero);
            Vector2 below = new(0f, FloorProbe), toSpawn = (Vector2)spawn.position - motor.Position;
            keepOut[0] = new Rect((Vector2)body.min - below, (Vector2)body.size + below);
            keepOut[1] = new Rect(keepOut[0].position + toSpawn, keepOut[0].size);
            GameObject supply = null;
            if (FindPosition(spawn.position, room, out var position))
            {
                supply = Object.Instantiate(template, position, Quaternion.identity, parent);
                supply.name = "Easy Mode Beer";
            }
            supplies.Add(spawn, supply);
        }

        private bool FindPosition(Vector2 origin, Rect room, out Vector2 position)
        {
            foreach (float offset in Offsets)
            {
                Vector2 probe = origin + new Vector2(offset, 0.25f);
                Physics2D.Raycast(probe, Vector2.down, solids, floors, FloorProbe);
                foreach (RaycastHit2D hit in floors)
                {
                    if (hit.distance <= 0f || hit.normal.y < 0.6f || hit.collider.GetComponentInParent<IPlatformSurface>() != null) continue;
                    position = hit.point + Vector2.up * 0.02f;
                    if (HasClearance(position, room)) return true;
                    break;
                }
            }

            // A high or moving checkpoint can have no nearby fixed ledge. Use a reachable airborne pickup.
            foreach (float height in AirHeights)
            {
                foreach (float offset in Offsets)
                {
                    position = origin + new Vector2(offset, height);
                    if (HasClearance(position, room)) return true;
                }
            }
            position = default;
            return false;
        }

        private bool HasClearance(Vector2 position, Rect room)
        {
            if (position.x < room.xMin + 0.45f || position.x > room.xMax - 0.45f ||
                position.y < room.yMin || position.y > room.yMax - 1.2f) return false;
            var reach = new Rect(position + new Vector2(-ReachSize.x * 0.5f, ReachLift), ReachSize);
            if (reach.Overlaps(keepOut[0]) || reach.Overlaps(keepOut[1])) return false;
            Physics2D.OverlapBox(reach.center, ReachSize, 0f, nearby, overlaps);
            return !overlaps.Exists(IsBlocked);
        }

        private bool IsBlocked(Collider2D hit)
        {
            if (hit.attachedRigidbody != null && hit.attachedRigidbody.gameObject == motor.gameObject) return false;
            return !hit.isTrigger || hit.GetComponent<Day3Bottle>() != null || hit.GetComponent<Day3AnchorBottle>() != null ||
                hit.GetComponent<Day3Danger>() != null || hit.GetComponentInParent<Day3Patrol>() != null ||
                (hit.GetComponent<LevelTrigger>() is LevelTrigger trigger && trigger.IsHazard);
        }

        private void ResetStreetSupplies()
        {
            foreach (GameObject supply in supplies.Values)
                if (supply != null) supply.GetComponent<Day3Bottle>().ResetBottle();
        }
    }
}
