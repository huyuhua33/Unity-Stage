using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider2D))]
    public sealed class StageSecretTunnel : MonoBehaviour
    {
        [SerializeField] private GameObject closedTunnelCover;
        [SerializeField, Tooltip("Local X range beneath the lamp. An empty range reveals on any contact.")]
        private Vector2 lampRevealRange;

        private readonly HashSet<Collider2D> occupants = new();
        private PlatformerMotor player;

        public bool IsRevealed => closedTunnelCover != null && !closedTunnelCover.activeSelf;

        private void OnEnable() => ResetTunnel();
        private void OnDisable() => ResetTunnel();

        private void OnTriggerEnter2D(Collider2D other) => RevealFor(other);
        private void OnTriggerStay2D(Collider2D other) => RevealFor(other);

        private void RevealFor(Collider2D other)
        {
            if (!isActiveAndEnabled || other.isTrigger || other.attachedRigidbody == null ||
                !other.attachedRigidbody.TryGetComponent(out PlatformerMotor motor))
                return;

            if (player == null)
            {
                player = motor;
                player.Respawned += ResetTunnel;
            }
            if (motor != player) return;

            occupants.Add(other);
            if (closedTunnelCover == null || IsRevealed) return;

            float localX = transform.InverseTransformPoint(motor.Position).x;
            if (lampRevealRange.x < lampRevealRange.y &&
                (localX < lampRevealRange.x || localX > lampRevealRange.y))
                return;

            closedTunnelCover.SetActive(false);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (occupants.Remove(other) && occupants.Count == 0) ResetTunnel();
        }

        private void FixedUpdate()
        {
            if (occupants.Count == 0) return;
            occupants.RemoveWhere(other => other == null || !other.enabled ||
                !other.gameObject.activeInHierarchy || other.attachedRigidbody == null ||
                !other.attachedRigidbody.simulated);
            if (occupants.Count == 0) ResetTunnel();
        }

        public void ResetTunnel()
        {
            if (player != null) player.Respawned -= ResetTunnel;
            player = null;
            occupants.Clear();
            if (closedTunnelCover != null) closedTunnelCover.SetActive(true);
        }
    }
}
