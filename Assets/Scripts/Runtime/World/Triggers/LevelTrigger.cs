using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(BoxCollider2D))]
    [MovedFrom(true, "OverMyDeadBody", "Assembly-CSharp", "StageOneZone")]
    public sealed class LevelTrigger : MonoBehaviour
    {
        public enum Kind { Hazard, Checkpoint, Exit }

        [SerializeField] private Kind kind;
        [SerializeField] private CharacterHazardKind hazard;
        [SerializeField, Tooltip("Highlight this obstacle with a matching danger outline.")]
        private bool showHazardOutline;
        [SerializeField] private bool pulseHazardOutline;
        [SerializeField, Tooltip("A character (NPC): never gets the danger outline.")] private bool character;
        [SerializeField] private Transform spawn;
        [SerializeField, Tooltip("Use the active room's checkpoint policy instead of the level's numbered sequence.")]
        private bool roomCheckpoint;
        [SerializeField, Min(1)] private int checkpointOrder = 1;
        [SerializeField] private string nextObjective;

        public Transform CheckpointSpawn => spawn;
        internal bool IsHazard => kind == Kind.Hazard;
        internal int CheckpointOrder => checkpointOrder;
        internal string CheckpointObjective => nextObjective;
        // NPCs you can bump into carry a contact caption; they are characters, not obstacles.
        private bool IsCharacter => character || TryGetComponent<NarrativeContactCaption>(out _);

        // Every hazard except characters and invisible fall zones is outlined; showHazardOutline also allows hitbox shapes.
        private void Start()
        {
            if (kind == Kind.Checkpoint && !roomCheckpoint && spawn != null && Camera.main != null
                && GameStages.TryGetStage(gameObject.scene.path, out var stage) && stage is GameStage.Day1 or GameStage.Day2)
            {
                var camera = Camera.main.GetComponent<RoomCameraController>();
                int frame = camera != null ? camera.RoomAt(spawn.position) : -1;
                if (frame >= 0)
                {
                    var bounds = camera.FrameBounds(frame);
                    var shape = GetComponent<BoxCollider2D>();
                    float low = transform.InverseTransformPoint(new Vector3(spawn.position.x, bounds.yMin)).y;
                    float high = transform.InverseTransformPoint(new Vector3(spawn.position.x, bounds.yMax)).y;
                    shape.offset = new Vector2(shape.offset.x, (low + high) * 0.5f);
                    shape.size = new Vector2(shape.size.x, Mathf.Abs(high - low));
                }
            }
            if (kind != Kind.Hazard || IsCharacter) return;
            if (showHazardOutline) { EnableHazardOutline(pulseHazardOutline); return; }
            if (hazard == CharacterHazardKind.Fall) return;
            // A hanging tube light only arms its hitbox as it drops; outline it while it hangs.
            HazardOutline.Attach(this, GetComponent<Collider2D>(), followHitbox: !TryGetComponent<StageFallingLight>(out _),
                pulse: pulseHazardOutline, hitboxFallback: false);
        }

        // Stage-specific composition can opt hazards in without changing shared prefab defaults.
        public void EnableHazardOutline(bool blink)
        {
            if (kind != Kind.Hazard || IsCharacter) return;
            showHazardOutline = true;
            pulseHazardOutline = blink;
            HazardOutline.Attach(this, GetComponent<Collider2D>(),
                followHitbox: false, pulse: pulseHazardOutline);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            Rigidbody2D body = other.attachedRigidbody;
            if (body == null || !body.TryGetComponent(out LevelProgressController progress))
                return;

            switch (kind)
            {
                case Kind.Hazard:
                    if (hazard == CharacterHazardKind.Fall || progress.TouchesHazard(GetComponent<Collider2D>()))
                        progress.ReceiveHazard(hazard);
                    break;
                case Kind.Checkpoint:
                    ActivateCheckpoint(progress);
                    break;
                case Kind.Exit:
                    progress.Complete();
                    break;
            }
        }

        internal void ActivateCheckpoint(LevelProgressController progress)
        {
            if (!isActiveAndEnabled || kind != Kind.Checkpoint) return;
            if (roomCheckpoint)
                progress.ActivateRoomCheckpoint(spawn);
            else
                progress.SetCheckpoint(checkpointOrder, spawn, nextObjective);
        }

        // A restored/powered obstacle must also catch an actor already inside its area.
        private void OnTriggerStay2D(Collider2D other)
        {
            if (kind == Kind.Hazard) OnTriggerEnter2D(other);
        }
    }
}
