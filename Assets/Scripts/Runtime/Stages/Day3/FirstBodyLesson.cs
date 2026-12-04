using OverMyDeadBody.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    // Optional exhibition lesson at the first warehouse gap. The normal skill performs the actual placement and warp.
    internal sealed class FirstBodyLesson : MonoBehaviour
    {
        private enum Step { Idle, Jump, Press, Return, Land }
        // Room-local center of the body in the recorded 3-1 crossing.
        private static readonly Vector2 GapTarget = new(7.05f, 4.92f);
        private Step step;
        private bool staffEnabled, completed;
        private TMP_Text caption;
        private string instruction, notice, pressText;
        private float noticeUntil, returnUntil;
        private Day3Route route;
        private Day3BodyController bodies;
        private CharacterAbilityController actor;
        private LevelProgressController progress;
        private SpriteRenderer marker;
        private BoxCollider2D plank;
        private RigidbodyConstraints2D previousConstraints;
        private Vector2 previousVelocity;

        private bool InLesson => staffEnabled && !completed && route != null && route.CurrentRoom == "L3-1" &&
            !progress.IsDebugFlightActive && !progress.IsDying && !progress.IsCompleted &&
            !(Autopilot.Instance != null && Autopilot.Instance.Active);
        internal bool WantsJumpFirst => InLesson && bodies.BodyCount == 0 && step != Step.Press;
        internal bool GuidingLanding => InLesson && (step == Step.Return || step == Step.Land);

        internal static bool TogglePressed(Keyboard keyboard) => keyboard != null &&
            (keyboard.digit9Key.wasPressedThisFrame || keyboard.numpad9Key.wasPressedThisFrame);

        internal void SetCaption(TMP_Text value)
        {
            caption = value;
            caption.transform.parent.gameObject.SetActive(false);
        }

        internal void Bind(string path, PlayerInput input)
        {
            ResetAttempt();
            if (bodies != null) bodies.Lesson = null;
            if (actor != null) actor.RuntimeReset -= ResetAttempt;
            if (marker != null) Destroy(marker.gameObject);
            marker = null;
            bodies = null;
            route = null;
            actor = null;
            if (path == GameStages.Path(GameStage.Intro))
            {
                staffEnabled = completed = false;
                notice = null;
            }
            if (path != GameStages.Path(GameStage.Day3) || input == null) return;
            bodies = input.GetComponent<Day3BodyController>();
            route = input.GetComponent<Day3Route>();
            actor = input.GetComponent<CharacterAbilityController>();
            progress = input.GetComponent<LevelProgressController>();
            bodies.Lesson = this;
            actor.RuntimeReset += ResetAttempt;
        }

        private void OnEnable() => ControlPrompts.Changed += RefreshKey;
        private void OnDisable()
        {
            ControlPrompts.Changed -= RefreshKey;
            ResetAttempt();
        }

        private void RefreshKey()
        {
            pressText = "按 " + ControlPrompts.Label("Player/Shadow") + "　留下身體";
            if (step == Step.Press) instruction = pressText;
        }

        private void Update()
        {
            if (TogglePressed(Keyboard.current) && !SimpleGameMenu.IsEnteringTextOrBinding && !SceneFlowManager.IsLoading)
            {
                staffEnabled = !staffEnabled;
                ResetAttempt(true);
                notice = staffEnabled ? "3-1 身體教學已開啟" : "3-1 身體教學已關閉";
                noticeUntil = Time.unscaledTime + 1.5f;
                Debug.Log("[3-1] " + notice);
            }
            if (!InLesson && step != Step.Idle) ResetAttempt(true);
            string text = notice != null && Time.unscaledTime < noticeUntil && step != Step.Press ? notice : instruction ?? "";
            if (caption.text != text) caption.text = text;
            var panel = caption.transform.parent.gameObject;
            if (panel.activeSelf != !string.IsNullOrEmpty(text)) panel.SetActive(!string.IsNullOrEmpty(text));
        }

        private void FixedUpdate()
        {
            if (!InLesson || SimpleGameMenu.BlocksGameplayInput) return;
            if (step == Step.Return || step == Step.Land)
            {
                if (plank == null || !plank.isActiveAndEnabled) { ResetAttempt(); return; }
                Bounds feet = actor.Shape.bounds;
                if (actor.Motor.IsGrounded && feet.min.y >= plank.bounds.max.y - 0.06f && actor.Shape.IsTouching(plank))
                {
                    completed = true;
                    ResetAttempt();
                    Debug.Log("[3-1] 已踩上自己留下的身體");
                }
                else if (step == Step.Return && Time.time >= returnUntil)
                    SetStep(Step.Land, "跳上你留下的身體");
                return;
            }
            if (!bodies.HasAnchor || actor.Grade == 0 || bodies.BodyCount > 0)
            {
                if (step != Step.Idle) ResetAttempt(true);
                return;
            }
            if (step == Step.Idle)
            {
                var room = route.CurrentRoomSpawn.GetComponentInParent<Day3Room>();
                if (marker == null)
                {
                    marker = new GameObject("3-1 Body Landing Guide").AddComponent<SpriteRenderer>();
                    marker.transform.SetParent(room.transform, false);
                    marker.transform.localPosition = GapTarget + Vector2.down * 0.17f;
                    marker.transform.localScale = Vector3.one * 0.46666667f;
                    marker.sprite = actor.GetComponentInChildren<RunnerPalette>().Find("fall_8", 1);
                    marker.color = new Color(0.75f, 1f, 1f, 0.38f);
                    marker.sortingOrder = 12;
                }
                marker.enabled = true;
                SetStep(Step.Jump, "往身體輪廓跳");
            }
            if (step != Step.Jump || actor.Motor.IsGrounded || actor.Motor.HasMotionControl || actor.Body.linearVelocity.y > 0f) return;
            Vector2 center = marker.transform.position + Vector3.up * 0.17f;
            Vector2 delta = new Vector2(actor.Body.position.x, actor.Shape.bounds.min.y + 0.17f) - center;
            if (Mathf.Abs(delta.x) > 0.65f || Mathf.Abs(delta.y) > 0.32f || !bodies.TryGetCollapsePosition(out _)) return;
            previousConstraints = actor.Body.constraints;
            previousVelocity = actor.Body.linearVelocity;
            actor.Body.linearVelocity = Vector2.zero;
            actor.Body.constraints |= RigidbodyConstraints2D.FreezePosition;
            RefreshKey();
            SetStep(Step.Press, pressText);
        }

        internal void Placed(BoxCollider2D body)
        {
            if (step != Step.Press) return;
            Release(false);
            plank = body;
            marker.enabled = false;
            returnUntil = Time.time + 1.5f;
            SetStep(Step.Return, "我回來了……身體還在那裡！");
        }

        private void SetStep(Step next, string text)
        {
            step = next;
            instruction = text;
            Debug.Log("[3-1] " + text);
        }

        private void Release(bool resumeFall)
        {
            if (step != Step.Press || actor == null) return;
            actor.Body.constraints = previousConstraints;
            if (resumeFall) actor.Body.linearVelocity = previousVelocity;
        }

        private void ResetAttempt() => ResetAttempt(false);
        private void ResetAttempt(bool resumeFall)
        {
            Release(resumeFall);
            step = Step.Idle;
            instruction = null;
            plank = null;
            if (marker != null) marker.enabled = false;
        }
    }
}
