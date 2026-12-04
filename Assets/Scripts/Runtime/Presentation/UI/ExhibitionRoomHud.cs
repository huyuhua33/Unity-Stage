using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    internal sealed class ExhibitionRoomHud
    {
        private const int HintThreshold = 30;
        private readonly Dictionary<string, int> deaths = new();
        private readonly TMP_Text roomLabel, hintLabel;
        private readonly Button hint;
        private LevelProgressController progress;
        private RoomCameraController camera;
        private PlatformerMotor motor;
        private string[] numberedFrames;
        private bool pending;

        internal ExhibitionRoomHud(TMP_Text roomLabel, Button hint, TMP_Text hintLabel)
        {
            this.roomLabel = roomLabel;
            this.hint = hint;
            this.hintLabel = hintLabel;
            hint.onClick.AddListener(Dismiss);
            ControlPrompts.Changed += RefreshHintLabel;
            LevelProgressController.Hurt += OnDeath;
            hint.gameObject.SetActive(false);
        }

        internal void EnterScene(string path, PlayerInput input)
        {
            progress = input != null ? input.GetComponent<LevelProgressController>() : null;
            motor = input != null ? input.GetComponent<PlatformerMotor>() : null;
            camera = Camera.main != null ? Camera.main.GetComponent<RoomCameraController>() : null;
            numberedFrames = null;
            string prefix = path == GameStages.Path(GameStage.Day1) ? "1-" :
                path == GameStages.Path(GameStage.Day2) ? "2-" : null;
            if (prefix != null && camera != null)
            {
                numberedFrames = new string[camera.RoomCount];
                for (int i = 0; i < numberedFrames.Length; i++) numberedFrames[i] = prefix + (i + 1);
            }
            Dismiss();
            SetRoom(null);
        }

        internal void ResetSession() => deaths.Clear();

        internal void Dispose()
        {
            ControlPrompts.Changed -= RefreshHintLabel;
            LevelProgressController.Hurt -= OnDeath;
        }

        private string Room(int frame)
        {
            if (progress == null) return null;
            if (!string.IsNullOrEmpty(progress.RoomId)) return progress.RoomId;
            return numberedFrames != null && frame >= 0 && frame < numberedFrames.Length ? numberedFrames[frame] : null;
        }

        private void OnDeath(CharacterHazardKind kind)
        {
            if (progress == null || ExhibitionTimer.Expired) return;
            // Physics may reach the next room before the camera updates, or fall below its bounds.
            int frame = numberedFrames != null && motor != null ? camera.RoomAt(motor.Position) : -1;
            string id = Room(frame >= 0 ? frame : camera != null ? camera.CurrentRoomIndex : -1);
            if (id == null) return;
            deaths.TryGetValue(id, out int count);
            deaths[id] = count + 1;
            if (deaths[id] == HintThreshold)
            {
                pending = true;
                RefreshHintLabel();
            }
        }

        internal void Refresh()
        {
            SetRoom(Room(camera != null ? camera.CurrentRoomIndex : -1));
            bool show = pending && !SimpleGameMenu.BlocksGameplayInput && !SceneFlowManager.IsLoading;
            if (hint.gameObject.activeSelf != show) hint.gameObject.SetActive(show);
        }

        private void SetRoom(string id)
        {
            var badge = roomLabel.transform.parent.gameObject;
            if (badge.activeSelf != (id != null)) badge.SetActive(id != null);
            if (id != null && roomLabel.text != id) roomLabel.text = id;
        }

        private void RefreshHintLabel()
        {
            if (pending)
                hintLabel.text = $"需要向工作人員要提示嗎？\n<size=75%>按 {ControlPrompts.Label("Game/Pause")} 收起</size>";
        }

        internal bool TryDismiss()
        {
            if (!hint.gameObject.activeSelf || SimpleGameMenu.BlocksGameplayInput) return false;
            Dismiss();
            return true;
        }

        private void Dismiss()
        {
            pending = false;
            hint.gameObject.SetActive(false);
        }
    }
}
