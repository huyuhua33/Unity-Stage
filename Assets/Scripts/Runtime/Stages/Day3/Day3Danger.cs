using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class Day3Danger : MonoBehaviour
    {
        [SerializeField] private CharacterHazardKind hazard = CharacterHazardKind.BrokenGlass;
        private void Start() => HazardOutline.Attach(this, GetComponent<BoxCollider2D>());
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.attachedRigidbody == null) return;
            if (other.attachedRigidbody.TryGetComponent<LevelProgressController>(out var progress)) progress.ReceiveHazard(hazard);
            else if (other.attachedRigidbody.TryGetComponent<Day3Patrol>(out var patrol)) patrol.gameObject.SetActive(false);
        }
    }
}
