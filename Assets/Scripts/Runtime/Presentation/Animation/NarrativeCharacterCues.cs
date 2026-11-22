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
        [SerializeField] private GameObject exclamation;
        [SerializeField] private float walkStopX;
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.2f;
        private Coroutine routine;
        private bool walking;

        private void OnEnable() { player.CueRequested += OnCue; player.Finished += OnFinished; }
        private void OnCue(string cue)
        {
            if (cue != "actor.approach-glass" && cue != "actor.surprised" && cue != "actor.drink") return;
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
            routine = null;
            player.CompleteCue(cue);
        }
        private void OnFinished(bool completed) => ClearCue();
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
            player.CueRequested -= OnCue;
            player.Finished -= OnFinished;
            bool interrupted = routine != null;
            ClearCue();
            if (interrupted) player.Cancel();
        }
    }
}
