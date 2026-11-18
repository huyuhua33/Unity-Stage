using OverMyDeadBody.Abilities;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class TunnelCardPlayers : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private GameObject closedTunnelCover;
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Sprite[] playingFrames;
        [SerializeField] private Sprite[] escapeFrames;
        [SerializeField, Min(0.01f)] private float playingFrameSeconds = 0.18f;
        [SerializeField, Min(0.01f)] private float escapeFrameSeconds = 0.08f;
        [SerializeField] private Vector2 proximityCenter = new(0f, 0.75f);
        [SerializeField] private Vector2 proximitySize = new(4f, 1.8f);

        private float elapsed;
        public bool HasTriggered { get; private set; }
        public bool HasEscaped { get; private set; }

        private void OnEnable() => ResetEncounter();

        private void Start()
        {
            // The assembly already binds its world state to the scene's player.
            if (player != null) return;
            var world = GetComponentInParent<LevelWorldState>();
            if (world != null && world.Character != null)
                player = world.Character.transform;
        }

        private void Update()
        {
            if (visual == null) return;
            bool closed = closedTunnelCover != null && closedTunnelCover.activeInHierarchy;
            visual.enabled = !closed && !HasEscaped;
            if (closed || HasEscaped) return;

            if (!HasTriggered)
            {
                if (player != null && player.gameObject.activeInHierarchy)
                {
                    Vector2 delta = (Vector2)transform.InverseTransformPoint(player.position) - proximityCenter;
                    Vector2 halfSize = proximitySize * 0.5f;
                    if (Mathf.Abs(delta.x) <= halfSize.x && Mathf.Abs(delta.y) <= halfSize.y)
                    {
                        HasTriggered = true;
                        elapsed = 0f;
                        ShowFrame(escapeFrames, 0);
                        return;
                    }
                }

                elapsed += Time.deltaTime;
                if (playingFrames != null && playingFrames.Length > 0)
                    ShowFrame(playingFrames, (int)(elapsed / Mathf.Max(0.01f, playingFrameSeconds)) % playingFrames.Length);
                return;
            }

            elapsed += Time.deltaTime;
            int frame = (int)(elapsed / Mathf.Max(0.01f, escapeFrameSeconds));
            if (escapeFrames == null || frame >= escapeFrames.Length)
            {
                HasEscaped = true;
                visual.enabled = false;
                return;
            }
            ShowFrame(escapeFrames, frame);
        }

        public void ResetEncounter()
        {
            elapsed = 0f;
            HasTriggered = false;
            HasEscaped = false;
            if (visual == null) return;
            ShowFrame(playingFrames, 0);
            visual.enabled = closedTunnelCover == null || !closedTunnelCover.activeInHierarchy;
        }

        private void ShowFrame(Sprite[] frames, int index)
        {
            if (visual != null && frames != null && index >= 0 && index < frames.Length)
                visual.sprite = frames[index];
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.75f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(proximityCenter, proximitySize);
        }
    }
}
