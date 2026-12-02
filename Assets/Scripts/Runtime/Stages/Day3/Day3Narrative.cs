using System.Collections;
using UnityEngine;

namespace OverMyDeadBody
{
    public sealed class Day3Narrative : LevelNarrative
    {
        public const string BottleStory = "day3.first-bottle";
        private const string BlackoutCue = "day3.blackout";

        [SerializeField] private Day3AnchorBottle storyBottle;
        [SerializeField] private Day3BodyController bodies;
        [SerializeField] private GameObject blackout;
        [SerializeField, Min(0.1f)] private float blackoutSeconds = 0.32f;
        private Coroutine blackoutRoutine;
        private bool demonstrated;

        protected override void OnEnable()
        {
            base.OnEnable();
            storyBottle.PickedUp += OnPickedUp;
            Player.CueRequested += OnCue;
            Player.Finished += OnFinished;
        }

        private void OnPickedUp(Day3BodyController collector)
        {
            if (collector != bodies || demonstrated || HasCompleted(BottleStory)) return;
            collector.GetComponent<Abilities.CharacterAbilityController>().CancelBufferedFart();
            Request(BottleStory);
        }

        private void OnCue(string cue)
        {
            if (cue == BlackoutCue && ReferenceEquals(Player.Owner, this))
                blackoutRoutine = StartCoroutine(Blackout());
        }

        private IEnumerator Blackout()
        {
            blackout.SetActive(true);
            // Render a black frame before changing the player's position.
            yield return null;
            demonstrated = bodies.HasAnchor && bodies.UseBody();
            yield return new WaitForSeconds(blackoutSeconds);
            blackoutRoutine = null;
            blackout.SetActive(false);
            Player.CompleteCue(BlackoutCue);
        }

        private void OnFinished(bool completed) => ClearBlackout();

        private void ClearBlackout()
        {
            if (blackoutRoutine != null) StopCoroutine(blackoutRoutine);
            blackoutRoutine = null;
            blackout.SetActive(false);
        }

        protected override void OnDisable()
        {
            storyBottle.PickedUp -= OnPickedUp;
            Player.CueRequested -= OnCue;
            Player.Finished -= OnFinished;
            base.OnDisable();
            ClearBlackout();
        }
    }
}
