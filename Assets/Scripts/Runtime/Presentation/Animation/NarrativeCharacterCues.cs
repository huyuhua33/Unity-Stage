using System.Collections;
using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    [DefaultExecutionOrder(1000)]
    public sealed class NarrativeCharacterCues : MonoBehaviour
    {
        [SerializeField] private NarrativePlayer player;
        [SerializeField] private PlatformerMotor actor;
        [SerializeField] private RunnerAnimator visual;
        [SerializeField] private RoomCameraController roomCamera;
        [SerializeField] private GameObject exclamation;
        [SerializeField] private float walkStopX;
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.2f;
        private Coroutine routine;
        private bool walking, demonstrating, zooming;
        private Camera cameraComponent;
        private Vector3 originalCameraPosition;
        private float originalCameraSize;

        private void OnEnable() { player.CueRequested += OnCue; player.Finished += OnFinished; }
        private void OnCue(string cue)
        {
            if (cue != "actor.approach-glass" && cue != "actor.surprised" && cue != "actor.drink" && cue != "actor.first-fart") return;
            ClearCue();
            routine = StartCoroutine(Execute(cue));
        }
        private IEnumerator Execute(string cue)
        {
            var body = actor.GetComponent<Rigidbody2D>();
            if (cue == "actor.approach-glass")
            {
                walking = true;
                float until = Time.time + 3f;
                while (actor.Position.x < walkStopX - 0.01f && Time.time < until)
                {
                    body.linearVelocity = new Vector2(Mathf.Min(walkSpeed, (walkStopX - actor.Position.x) / Time.fixedDeltaTime), body.linearVelocity.y);
                    yield return new WaitForFixedUpdate();
                }
                body.linearVelocity = new Vector2(0, body.linearVelocity.y);
                walking = false;
            }
            else if (cue == "actor.surprised")
            {
                if (exclamation != null) exclamation.SetActive(true);
                yield return new WaitForSeconds(0.65f);
                if (exclamation != null) exclamation.SetActive(false);
            }
            else if (cue == "actor.drink")
                yield return new WaitForSeconds(Mathf.Max(0.1f, visual.PlayDrinkPresentation()));
            else
            {
                var character = actor.GetComponent<CharacterAbilityController>();
                if (character.Grade != 1 || !player.TryYieldMotion(cue) || !character.TryUseSkill("drunk-shadow"))
                {
                    routine = null;
                    player.Cancel();
                    yield break;
                }
                demonstrating = true;
                BeginZoom();
                float until = Time.time + 8f;
                yield return new WaitForFixedUpdate();
                // The existing skill applies propulsion; the narrative waits for actual landing.
                while (Time.time < until && (Time.time < until - 7.75f || !actor.IsGrounded || actor.HasMotionControl))
                    yield return new WaitForFixedUpdate();
                if (!actor.IsGrounded)
                {
                    routine = null;
                    player.Cancel();
                    yield break;
                }
                demonstrating = false;
                EndZoom();
            }
            routine = null;
            player.CompleteCue(cue);
        }

        private void BeginZoom()
        {
            if (roomCamera == null) return;
            cameraComponent = roomCamera.GetComponent<Camera>();
            originalCameraPosition = cameraComponent.transform.position;
            originalCameraSize = cameraComponent.orthographicSize;
            zooming = true;
        }
        private void LateUpdate()
        {
            if (!zooming || cameraComponent == null) return;
            Vector3 focus = actor.transform.position + Vector3.up;
            focus.z = originalCameraPosition.z;
            cameraComponent.transform.position = Vector3.Lerp(originalCameraPosition, focus, 0.65f);
            cameraComponent.orthographicSize = originalCameraSize * 0.7f;
        }
        private void EndZoom()
        {
            if (zooming && cameraComponent != null)
            {
                cameraComponent.transform.position = originalCameraPosition;
                cameraComponent.orthographicSize = originalCameraSize;
                roomCamera.RequestCut();
            }
            zooming = false;
        }
        private void OnFinished(bool completed) => ClearCue();
        private void ClearCue()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (demonstrating && actor != null) actor.GetComponent<CharacterAbilityController>().InterruptSkill();
            if (walking && actor != null)
            {
                var body = actor.GetComponent<Rigidbody2D>();
                body.linearVelocity = new Vector2(0, body.linearVelocity.y);
            }
            demonstrating = walking = false;
            if (exclamation != null) exclamation.SetActive(false);
            EndZoom();
        }
        private void OnDisable()
        {
            player.CueRequested -= OnCue;
            player.Finished -= OnFinished;
            bool interrupted = routine != null;
            ClearCue();
            if (interrupted) player.Cancel();
        }
    }
}
