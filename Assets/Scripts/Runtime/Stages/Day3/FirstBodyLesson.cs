using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    // Optional staff hint. The runner uses the regular movement and placement rules.
    internal sealed class FirstBodyLesson : MonoBehaviour
    {
        private bool staffEnabled, completed;
        private TMP_Text caption;
        private Day3Route route;
        private Day3BodyController bodies;
        private string notice;
        private float noticeUntil;

        internal static bool TogglePressed(Keyboard keyboard) => keyboard != null &&
            (keyboard.digit9Key.wasPressedThisFrame || keyboard.numpad9Key.wasPressedThisFrame);

        internal void SetCaption(TMP_Text value)
        {
            caption = value;
            caption.transform.parent.gameObject.SetActive(false);
        }

        internal void Bind(string path, PlayerInput input)
        {
            if (path == GameStages.Path(GameStage.Intro))
            {
                staffEnabled = completed = false;
                notice = null;
            }
            route = path == GameStages.Path(GameStage.Day3) && input != null ? input.GetComponent<Day3Route>() : null;
            bodies = route != null ? route.GetComponent<Day3BodyController>() : null;
        }

        private void Update()
        {
            if (TogglePressed(Keyboard.current) && !SimpleGameMenu.IsEnteringTextOrBinding && !SceneFlowManager.IsLoading)
            {
                staffEnabled = !staffEnabled;
                notice = staffEnabled ? "3-1 身體提示已開啟" : "3-1 身體提示已關閉";
                noticeUntil = Time.unscaledTime + 1.5f;
            }
            string text = "";
            if (staffEnabled && !completed && route != null && route.CurrentRoom == "L3-1" &&
                Autopilot.Instance?.Active != true)
            {
                completed = bodies.BodyCount > 0;
                if (!completed && bodies.HasAnchor)
                    text = "按 " + ControlPrompts.Label("Player/Shadow") + " 可以留下身體";
            }
            if (notice != null && Time.unscaledTime < noticeUntil) text = notice;
            if (caption.text != text) caption.text = text;
            var panel = caption.transform.parent.gameObject;
            if (panel.activeSelf != (text.Length > 0)) panel.SetActive(text.Length > 0);
        }
    }
}
