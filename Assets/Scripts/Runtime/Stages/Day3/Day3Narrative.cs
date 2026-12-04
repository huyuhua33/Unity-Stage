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
        [SerializeField] private SpriteRenderer bodyPlacementGuide;
        [SerializeField] private GameObject blackout;
        [SerializeField, Min(0.1f)] private float blackoutSeconds = 0.32f;
        private RunnerAnimator visual;
        private Day3Route route;
        private Coroutine blackoutRoutine;
        private bool demonstrated;

        private void Awake()
        {
            visual = Actor.GetComponentInChildren<RunnerAnimator>(true);
            route = Actor.GetComponent<Day3Route>();
        }

        private void LateUpdate()
        {
            if (bodyPlacementGuide == null) return;
            bodyPlacementGuide.enabled = route.CurrentRoom == "L3-0" &&
                !bodies.HasBodyNear(bodyPlacementGuide.transform.position);
        }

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
            if (visual != null && bodies.TryGetCollapsePosition(out Vector2 collapsePosition))
            {
                if (Actor.Position.x != collapsePosition.x) Actor.Relocate(collapsePosition);
                yield return visual.PlayCollapseAnimation();
            }
            blackout.SetActive(true);
            // Render a black frame before changing the player's position.
            yield return null;
            if (visual != null) visual.EndCollapseAnimation();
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
            if (visual != null) visual.EndCollapseAnimation();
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
