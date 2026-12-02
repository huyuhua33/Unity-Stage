using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class LevelSelectionMap : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform launchButton;
        [SerializeField] private LevelMapLocation firstLocation;
        [SerializeField] private SimpleGameMenu pauseMenu;
        [SerializeField] private GameObject selectionControls;
        [SerializeField] private LevelMapTravel travel;

        private LevelMapLocation preview;
        private Coroutine travelRoutine;
        private bool restorePauseMenu;
        private bool titleAvailable;
        private int closedAtFrame = -1;

        private bool IsOpen => panel.activeSelf;
        public bool BlocksTitleInput => IsOpen || closedAtFrame == Time.frameCount;
        internal bool IsTravelling => travelRoutine != null;

        public void SetTitleAvailable(bool available)
        {
            titleAvailable = available;
            if (!available) Close();
            if (launchButton == null) return;
            if (available) RefreshShortcut();
            launchButton.gameObject.SetActive(available && isActiveAndEnabled && !IsOpen);
        }

        private void OnEnable() => ControlPrompts.Changed += RefreshShortcut;

        private void RefreshShortcut()
        {
            var label = launchButton?.Find("Shortcut")?.GetComponent<TMP_Text>();
            if (label == null) return;
            label.enableAutoSizing = true;
            label.fontSizeMin = 22f;
            label.fontSizeMax = 27f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = $"[{ControlPrompts.Label("Game/LevelMap")}]";
        }

        public bool IsLaunchPosition(Vector2 position) => launchButton.gameObject.activeInHierarchy
            && RectTransformUtility.RectangleContainsScreenPoint(launchButton, position);

        public void Open()
        {
            if (!isActiveAndEnabled || !titleAvailable || IsOpen || SceneFlowManager.IsLoading
                || SimpleGameMenu.BlocksGameplayInput) return;

            restorePauseMenu = pauseMenu != null && pauseMenu.enabled;
            if (restorePauseMenu) pauseMenu.enabled = false;
            launchButton.gameObject.SetActive(false);
            panel.SetActive(true);
            Preview(firstLocation);
            EventSystem.current?.SetSelectedGameObject(firstLocation.gameObject);
        }

        public void Close()
        {
            if (!IsOpen || SceneFlowManager.IsLoading) return;
            Dismiss();
            if (titleAvailable && launchButton != null) launchButton.gameObject.SetActive(true);
        }

        internal void Preview(LevelMapLocation location)
        {
            if (preview == location) return;
            if (preview != null) preview.SetLit(false);
            preview = location;
            if (preview != null) preview.SetLit(true);
        }

        internal bool TryTravel(string origin, string destination, Action arrived)
        {
            if (travel == null || !travel.TryLocate(origin, destination, out int start, out int end)) return false;
            var locations = GetComponentsInChildren<LevelMapLocation>(true);
            var destinationLocation = Array.Find(locations, item => item.MatchesScene(destination));
            if (destinationLocation == null) return false;
            var originLocation = Array.Find(locations, item => item.MatchesScene(origin));

            ClearSelection();
            launchButton.gameObject.SetActive(false);
            selectionControls.SetActive(false);
            panel.SetActive(true);
            Preview(originLocation != null ? originLocation : destinationLocation);
            Action departed = originLocation != null ? () => Preview(destinationLocation) : null;
            travelRoutine = StartCoroutine(Travel(start, end, departed, arrived));
            return true;
        }

        private IEnumerator Travel(int start, int end, Action departed, Action arrived)
        {
            yield return travel.Run(start, end, departed);
            travelRoutine = null;
            arrived();
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (KeyboardBindings.Action("Game/Pause")?.WasPressedThisFrame() == true
                || Gamepad.current?.buttonEast.wasPressedThisFrame == true)
                Close();
        }

        private void LateUpdate()
        {
            var events = EventSystem.current;
            if (IsOpen && !SceneFlowManager.IsLoading && events != null && events.currentSelectedGameObject == null)
                events.SetSelectedGameObject((preview != null ? preview : firstLocation).gameObject);
        }

        private void OnDisable()
        {
            ControlPrompts.Changed -= RefreshShortcut;
            if (panel != null && IsOpen) Dismiss();
        }

        private void Dismiss()
        {
            ClearSelection();
            panel.SetActive(false);
            if (travelRoutine != null)
            {
                StopCoroutine(travelRoutine);
                travelRoutine = null;
            }
            if (selectionControls != null && !selectionControls.activeSelf)
            {
                travel.Hide();
                selectionControls.SetActive(true);
            }

            Preview(null);
            closedAtFrame = Time.frameCount;
            if (restorePauseMenu && pauseMenu != null) pauseMenu.enabled = true;
            restorePauseMenu = false;
        }

        private void ClearSelection()
        {
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null
                && events.currentSelectedGameObject.transform.IsChildOf(panel.transform))
                events.SetSelectedGameObject(null);
        }
    }
}
