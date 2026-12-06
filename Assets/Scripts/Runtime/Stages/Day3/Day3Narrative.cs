using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    public sealed class Day3Narrative : LevelNarrative
    {
        public const string BottleStory = "day3.first-bottle";
        private const string BlackoutCue = "day3.blackout";
        private enum IntroStep { FirstBottle, Story, Finished }

        [SerializeField] private Day3AnchorBottle storyBottle;
        [SerializeField] private Day3BodyController bodies;
        [SerializeField] private SpriteRenderer bodyPlacementGuide;
        [SerializeField] private GameObject blackout;
        [SerializeField, Min(0.1f)] private float blackoutSeconds = 0.32f;
        private RunnerAnimator visual;
        private PlayerInput deviceInput;
        private Day3Route route;
        private Coroutine blackoutRoutine;
        private IntroStep step;
        internal bool IntroFinished => step == IntroStep.Finished;
        internal bool WaitingForBodyPress { get; private set; }

        private void Awake()
        {
            visual = Actor.GetComponentInChildren<RunnerAnimator>(true);
            deviceInput = Actor.GetComponent<PlayerInput>();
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
            deviceInput.onActionTriggered += OnBodyAction;
        }

        private void OnBodyAction(InputAction.CallbackContext context)
        {
            if (context.performed && context.action.name == "Shadow") ConfirmBodyPress();
        }

        internal void ConfirmBodyPress()
        {
            if (WaitingForBodyPress && Time.timeScale > 0f && !SimpleGameMenu.BlocksGameplayInput)
                WaitingForBodyPress = false;
        }

        private void OnPickedUp(Day3BodyController collector)
        {
            if (collector != bodies || step != IntroStep.FirstBottle) return;
            step = IntroStep.Story;
            collector.GetComponent<Abilities.CharacterAbilityController>().CancelBufferedFart();
            Request(BottleStory);
        }

        private void OnCue(string cue)
        {
            if (cue != BlackoutCue || !ReferenceEquals(Player.Owner, this)) return;
            if (bodies.HasAnchor) blackoutRoutine = StartCoroutine(Blackout());
            else Player.Cancel();
        }

        private IEnumerator Blackout()
        {
            var cue = Player.Sequence.GetStep(Player.StepIndex);
            Player.View.Show(null, Player.ResolveText?.Invoke(cue.lineId, cue.text) ?? cue.text, showContinue: false);
            WaitingForBodyPress = true;
            while (WaitingForBodyPress) yield return null;
            Player.View.Hide();
            if (visual != null && bodies.TryGetCollapsePosition(out Vector2 collapsePosition))
            {
                if (Actor.Position.x != collapsePosition.x) Actor.Relocate(collapsePosition);
                yield return visual.PlayCollapseAnimation();
            }
            blackout.SetActive(true);
            // Render a black frame before changing the player's position.
            yield return null;
            if (visual != null) visual.EndCollapseAnimation();
            if (bodies.HasAnchor) bodies.UseBody();
            yield return new WaitForSeconds(blackoutSeconds);
            blackoutRoutine = null;
            blackout.SetActive(false);
            Player.CompleteCue(BlackoutCue);
        }

        private void OnFinished(bool _)
        {
            ClearBlackout();
            if (step != IntroStep.Story) return;
            // Dismissing the lesson early also hands control back to the player.
            step = IntroStep.Finished;
        }

        protected override void OnRespawn()
        {
            if (step == IntroStep.Story) step = IntroStep.FirstBottle;
            base.OnRespawn();
        }

        private void ClearBlackout()
        {
            if (blackoutRoutine != null)
            {
                StopCoroutine(blackoutRoutine);
                Player.View.Hide();
            }
            blackoutRoutine = null;
            WaitingForBodyPress = false;
            if (visual != null) visual.EndCollapseAnimation();
            blackout.SetActive(false);
        }

        protected override void OnDisable()
        {
            deviceInput.onActionTriggered -= OnBodyAction;
            storyBottle.PickedUp -= OnPickedUp;
            Player.CueRequested -= OnCue;
            Player.Finished -= OnFinished;
            base.OnDisable();
            ClearBlackout();
        }
    }
}
