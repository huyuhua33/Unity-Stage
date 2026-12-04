using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class Day3Danger : MonoBehaviour
    {
        [SerializeField] private CharacterHazardKind hazard = CharacterHazardKind.BrokenGlass;
        [SerializeField] private bool showOutline = true;
        [SerializeField] private SpriteRenderer outlineVisual;

        private void Start()
        {
            if (!showOutline) return;
            HazardOutline.Attach(this, GetComponent<Collider2D>(), visual: outlineVisual, pulse: true);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            OnTriggerStay2D(other);
            if (other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent<Day3Patrol>(out var patrol))
                patrol.gameObject.SetActive(false);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (isActiveAndEnabled && other.attachedRigidbody != null &&
                other.attachedRigidbody.TryGetComponent<LevelProgressController>(out var progress) && progress.TouchesHazard(GetComponent<Collider2D>()))
                progress.ReceiveHazard(hazard);
        }
    }
}
