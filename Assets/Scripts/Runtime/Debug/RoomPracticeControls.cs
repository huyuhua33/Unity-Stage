using UnityEngine;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    internal sealed class RoomPracticeControls : MonoBehaviour
    {
        private static string arrivingAt;
        private static bool arriveAtLast;
        private GameStage stage;
        private LevelProgressController progress;
        private Day3Route route;
        private RoomCameraController cameraRooms;
        private InputAction back, forward, demonstrate;
        private RoomGhost ghost;
        private PlatformerMotor motor;
        private int Frame
        {
            get
            {
                if (route != null) return route.RoomIndex;
                // A dialogue can focus the camera before it has selected its first room.
                int index = cameraRooms.RoomAt(motor.Position);
                return index >= 0 ? index : cameraRooms.CurrentRoomIndex;
            }
        }
        private int Count => route != null ? route.RoomCount : cameraRooms.RoomCount;
        private string RoomKey => route != null ? progress.RoomId : ((int)stage) + "-" + (Frame + 1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPending() => arrivingAt = null;

        private void Awake()
        {
            GameStages.TryGetStage(gameObject.scene.path, out stage);
            progress = GetComponent<LevelProgressController>();
            motor = GetComponent<PlatformerMotor>();
            route = GetComponent<Day3Route>();
            cameraRooms = Camera.main.GetComponent<RoomCameraController>();
            back = KeyboardBindings.Action("Game/PreviousRoom");
            forward = KeyboardBindings.Action("Game/NextRoom");
            demonstrate = KeyboardBindings.Action("Game/RoomGhost");
        }
        private void OnEnable()
        {
            back.performed += Previous;
            forward.performed += Next;
            demonstrate.performed += ShowGhost;
        }
        private void OnDisable()
        {
            back.performed -= Previous;
            forward.performed -= Next;
            demonstrate.performed -= ShowGhost;
            if (ghost != null) Destroy(ghost.gameObject);
        }
        private void Update()
        {
            if (arrivingAt != null && !SceneFlowManager.IsLoading)
            {
                bool landAtEnd = arrivingAt == gameObject.scene.path && arriveAtLast;
                arrivingAt = null;
                if (landAtEnd) Jump(Count - 1);
            }
            if (ghost != null && ghost.Room != RoomKey) Destroy(ghost.gameObject);
        }
        private bool CanUse => isActiveAndEnabled && !SimpleGameMenu.BlocksGameplayInput &&
            !SceneFlowManager.IsLoading && !progress.IsDying && !progress.IsCompleted && Frame >= 0;
        private void Previous(InputAction.CallbackContext _) => Step(-1);
        private void Next(InputAction.CallbackContext _) => Step(1);
        private void ShowGhost(InputAction.CallbackContext _)
        {
            if (!CanUse) return;
            if (ghost != null) { ghost.gameObject.SetActive(false); Destroy(ghost.gameObject); }
            ghost = RoomGhost.Play(RoomKey, GetComponentInChildren<RunnerPalette>());
        }
        private void Step(int direction)
        {
            if (!CanUse) return;
            int next = Frame + direction;
            if (next >= 0 && next < Count) { Jump(next); return; }
            var target = (GameStage)((int)stage + direction);
            if (target < GameStage.Day1 || target > GameStage.Day5) return;
            string path = GameStages.Path(target);
            if (!SceneFlowManager.TryLoadScene(path)) return;
            Autopilot.Instance?.SetActive(false);
            arrivingAt = path;
            arriveAtLast = direction < 0;
        }
        private void Jump(int index)
        {
            Autopilot.Instance?.SetActive(false);
            LeaderboardRun.Invalidate();
            if (route != null) { route.JumpToRoom(index); return; }
            LevelTrigger checkpoint = null;
            if (index != 0)
            {
                foreach (var marker in FindObjectsByType<LevelTrigger>())
                    if (marker.CheckpointSpawn != null && cameraRooms.RoomAt(marker.CheckpointSpawn.position) == index)
                    { checkpoint = marker; break; }
                if (checkpoint == null) return;
            }
            progress.JumpToNumberedCheckpoint(checkpoint);
            cameraRooms.RequestCut();
        }
    }
}
