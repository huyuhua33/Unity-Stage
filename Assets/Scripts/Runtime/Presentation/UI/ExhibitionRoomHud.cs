using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    internal sealed class ExhibitionRoomHud
    {
        private const int HintDeaths = 5;
        private const int EasyModeOfferDeaths = 10;
        private const int EasyModeEnableDeaths = 20;

        private enum DeathPrompt { None, Hint, EasyModeOffer, EasyModeEnabled }

        private readonly Dictionary<string, int> deaths = new();
        private readonly TMP_Text roomLabel, deathPrompt;
        private readonly GameObject promptPanel;
        private readonly Action enableEasyMode;
        private LevelProgressController progress;
        private RoomCameraController camera;
        private PlatformerMotor motor;
        private string[] numberedFrames;
        private DeathPrompt activePrompt;

        internal ExhibitionRoomHud(TMP_Text roomLabel, TMP_Text deathPrompt, Action enableEasyMode)
        {
            this.roomLabel = roomLabel;
            this.deathPrompt = deathPrompt;
            this.enableEasyMode = enableEasyMode;
            promptPanel = deathPrompt.transform.parent.gameObject;
            KeyboardBindings.Changed += RefreshPromptLabel;
            LevelProgressController.Hurt += OnDeath;
            promptPanel.SetActive(false);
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
            ClearPrompt();
            SetRoom(null);
        }

        internal void ResetSession() => deaths.Clear();

        internal void Dispose()
        {
            KeyboardBindings.Changed -= RefreshPromptLabel;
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
            if (progress == null) return;
            // Physics may reach the next room before the camera updates, or fall below its bounds.
            int frame = numberedFrames != null && motor != null ? camera.RoomAt(motor.Position) : -1;
            string id = Room(frame >= 0 ? frame : camera != null ? camera.CurrentRoomIndex : -1);
            if (id == null) return;
            deaths.TryGetValue(id, out int count);
            deaths[id] = ++count;

            if (count == EasyModeEnableDeaths && !EasyModeSupplies.Enabled)
                enableEasyMode();
        }

        internal void Refresh()
        {
            string room = Room(camera != null ? camera.CurrentRoomIndex : -1);
            SetRoom(room);

            bool inRoom = room != null && !progress.IsCompleted &&
                !SimpleGameMenu.BlocksGameplayInput && !SceneFlowManager.IsLoading;
            SetPrompt(inRoom && deaths.TryGetValue(room, out int count) ? PromptFor(count) : DeathPrompt.None);
        }

        private static DeathPrompt PromptFor(int count)
        {
            if (count >= EasyModeEnableDeaths && EasyModeSupplies.Enabled)
                return DeathPrompt.EasyModeEnabled;
            if (count >= EasyModeOfferDeaths && count < EasyModeEnableDeaths && !EasyModeSupplies.Enabled)
                return DeathPrompt.EasyModeOffer;
            return count >= HintDeaths ? DeathPrompt.Hint : DeathPrompt.None;
        }

        private void SetRoom(string id)
        {
            var badge = roomLabel.transform.parent.gameObject;
            if (badge.activeSelf != (id != null)) badge.SetActive(id != null);
            if (id != null && roomLabel.text != id) roomLabel.text = id;
        }

        private void SetPrompt(DeathPrompt prompt)
        {
            if (activePrompt == prompt) return;
            activePrompt = prompt;
            RefreshPromptLabel();
            bool show = prompt != DeathPrompt.None;
            if (promptPanel.activeSelf != show) promptPanel.SetActive(show);
        }

        private void RefreshPromptLabel()
        {
            if (activePrompt == DeathPrompt.None) return;
            string key = BoundKey(activePrompt == DeathPrompt.Hint ? "Game/RoomGhost" : "Game/ToggleEasyMode");
            deathPrompt.text = activePrompt switch
            {
                DeathPrompt.Hint => key == null ? "可在操作設定綁定提示鍵" : $"按 {key} 看提示",
                DeathPrompt.EasyModeOffer => $"要開啟簡單模式嗎？\n<size=85%>{EasyModeInstruction(key, "開啟")}</size>",
                DeathPrompt.EasyModeEnabled => $"已開啟簡單模式\n<size=85%>{EasyModeInstruction(key, "關閉")}</size>",
                _ => ""
            };
        }

        private static string EasyModeInstruction(string key, string verb) =>
            key == null ? $"在操作設定綁定按鍵後即可{verb}" : $"按 {key} {verb}";

        private static string BoundKey(string path)
        {
            var action = KeyboardBindings.Action(path);
            foreach (int slot in KeyboardBindings.Slots(action))
            {
                if (!string.IsNullOrEmpty(action.bindings[slot].effectivePath))
                    return KeyboardBindings.KeyLabel(action, slot);
            }
            return null;
        }

        internal void ClearPrompt() => SetPrompt(DeathPrompt.None);
    }
}
