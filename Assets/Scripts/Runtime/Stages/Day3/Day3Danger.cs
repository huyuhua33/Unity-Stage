using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class Day3Danger : MonoBehaviour
    {
        [SerializeField] private CharacterHazardKind hazard = CharacterHazardKind.BrokenGlass;
        [SerializeField] private bool showOutline = true;

        private void Start()
        {
            if (!showOutline || (TryGetComponent(out Day3Faller faller) && faller.UsesSpriteFrames)) return;
            Color family = hazard == CharacterHazardKind.BrokenGlass
                ? new Color(0.52f, 0.65f, 1f) : new Color(1f, 0.76f, 0.25f);
            HazardOutline.Attach(this, GetComponent<Collider2D>(), family, pulse: true);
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
                other.attachedRigidbody.TryGetComponent<LevelProgressController>(out var progress))
                progress.ReceiveHazard(hazard);
        }
    }
}
