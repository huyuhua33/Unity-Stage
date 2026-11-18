using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider2D))]
    public sealed class NarrativeTrigger : MonoBehaviour
    {
        public enum Activation { OnEnter, Interact }
        [SerializeField] private NarrativePlayer player;
        [SerializeField] private NarrativeSequence sequence;
        [SerializeField] private Activation activation;
        [SerializeField] private bool once = true;
        [SerializeField] private PlatformerMotor requiredActor;
        [SerializeField] private GameObject interactionPrompt;

        private readonly HashSet<Collider2D> occupants = new();
        private PlatformerMotor candidate;
        private NarrativeInput narrativeInput;
        private bool subscribed;
        public bool HasCompleted { get; private set; }
        public bool CanInteract => activation == Activation.Interact && candidate != null &&
                                   (!once || !HasCompleted) && player != null && !player.IsPlaying;

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
        private void OnEnable()
        {
            narrativeInput = player != null ? player.GetComponent<NarrativeInput>() : null;
            if (narrativeInput != null) narrativeInput.InteractPressed += Interact;
        }
        private void Update()
        {
            occupants.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
            if (occupants.Count == 0) candidate = null;
            if (interactionPrompt != null) interactionPrompt.SetActive(CanInteract);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.attachedRigidbody == null ||
                !other.attachedRigidbody.TryGetComponent(out PlatformerMotor motor) ||
                (requiredActor != null && requiredActor != motor) ||
                (candidate != null && candidate != motor)) return;
            bool first = occupants.Count == 0;
            candidate = motor;
            occupants.Add(other);
            if (first && activation == Activation.OnEnter) TryStart(motor);
        }
        private void OnTriggerExit2D(Collider2D other)
        {
            occupants.Remove(other);
            if (occupants.Count == 0) candidate = null;
        }
        public void Interact() { if (CanInteract) TryStart(candidate); }

        public bool TryStart(PlatformerMotor motor)
        {
            if (!isActiveAndEnabled || (once && HasCompleted) || player == null || motor == null ||
                (requiredActor != null && requiredActor != motor)) return false;
            if (!player.TryPlay(sequence, motor, this)) return false;
            player.Finished += OnFinished;
            subscribed = true;
            return true;
        }
        private void OnFinished(bool completed)
        {
            HasCompleted |= completed;
            Unsubscribe();
        }
        private void Unsubscribe()
        {
            if (subscribed && player != null) player.Finished -= OnFinished;
            subscribed = false;
        }
        public void ResetTrigger() => HasCompleted = false;
        private void OnDisable()
        {
            if (narrativeInput != null) narrativeInput.InteractPressed -= Interact;
            narrativeInput = null;
            if (player != null) player.CancelOwned(this);
            Unsubscribe();
            occupants.Clear();
            candidate = null;
            if (interactionPrompt != null) interactionPrompt.SetActive(false);
        }
    }
}
