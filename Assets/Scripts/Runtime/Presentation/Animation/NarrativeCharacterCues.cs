using System.Collections;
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
        [SerializeField] private NarrativeSequence focusSequence;
        [SerializeField] private GameObject exclamation;
        [SerializeField] private float walkStopX;
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.2f;
        private Coroutine routine;
        private bool walking;
        private RoomCameraFocus cameraFocus;

        private void Awake()
        {
            if (roomCamera != null) cameraFocus = new RoomCameraFocus(roomCamera, actor.transform);
        }
        private void OnEnable()
        {
            player.Started += OnStarted;
            player.CueRequested += OnCue;
            player.Finished += OnFinished;
        }
        private void OnStarted()
        {
            if (player.Sequence == focusSequence) cameraFocus?.Begin();
        }
        private void OnCue(string cue)
        {
            if (cue == "camera.return")
            {
                if (cameraFocus != null && cameraFocus.IsActive)
                    routine = StartCoroutine(ReturnCamera(cue));
                else
                    player.CompleteCue(cue);
                return;
            }
            if (!IsWalkCue(cue) && cue != "actor.surprised" && cue != "actor.drink") return;
            ClearCue();
            routine = StartCoroutine(Execute(cue));
        }
        private IEnumerator Execute(string cue)
        {
            var body = actor.GetComponent<Rigidbody2D>();
            if (IsWalkCue(cue))
            {
                walking = true;
                float until = Time.time + 3f;
                float direction = cue == "actor.walk-to-mark" ? Mathf.Sign(walkStopX - actor.Position.x) : 1f;
                while (direction * (walkStopX - actor.Position.x) > 0.01f && Time.time < until)
                {
                    body.linearVelocity = new Vector2(Mathf.Clamp((walkStopX - actor.Position.x) / Time.fixedDeltaTime, -walkSpeed, walkSpeed), body.linearVelocity.y);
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
            routine = null;
            player.CompleteCue(cue);
        }

        private static bool IsWalkCue(string cue) => cue == "actor.approach-glass" || cue == "actor.walk-to-mark";
        private IEnumerator ReturnCamera(string cue)
        {
            cameraFocus.BeginReturn();
            yield return new WaitForSecondsRealtime(RoomCameraFocus.DefaultDuration);
            cameraFocus.Restore();
            routine = null;
            player.CompleteCue(cue);
        }
        private void LateUpdate() => cameraFocus?.Update();
        private void OnFinished(bool completed)
        {
            ClearCue();
            cameraFocus?.Restore();
        }
        private void ClearCue()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (walking && actor != null)
            {
                var body = actor.GetComponent<Rigidbody2D>();
                body.linearVelocity = new Vector2(0, body.linearVelocity.y);
            }
            walking = false;
            if (exclamation != null) exclamation.SetActive(false);
        }
        private void OnDisable()
        {
            player.Started -= OnStarted;
            player.CueRequested -= OnCue;
            player.Finished -= OnFinished;
            bool interrupted = routine != null || (cameraFocus != null && cameraFocus.IsActive);
            OnFinished(false);
            if (interrupted) player.Cancel();
        }
    }
}
