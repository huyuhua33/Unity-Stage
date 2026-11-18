using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class Day3Collectible : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        private Day3Route follower;
        private PlatformerMotor motor;
        private Vector3 home;
        private bool banked;
        private void Awake() => home = transform.position;
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (banked || follower != null || other.attachedRigidbody == null) return;
            if (other.attachedRigidbody.TryGetComponent<Day3Route>(out var route))
            {
                follower = route;
                motor = route.GetComponent<PlatformerMotor>();
            }
        }
        private void Update()
        {
            if (follower == null || banked) return;
            transform.position = Vector3.Lerp(transform.position, follower.transform.position + new Vector3(-0.7f, 0.8f), Time.deltaTime * 9f);
            if (!motor.IsGrounded) return;
            banked = true;
            follower.CollectCap();
            foreach (var renderer in GetComponentsInChildren<SpriteRenderer>()) renderer.enabled = false;
            GetComponent<BoxCollider2D>().enabled = false;
        }
        public void ResetPending()
        {
            if (banked) return;
            follower = null;
            motor = null;
            transform.position = home;
        }
    }
}
