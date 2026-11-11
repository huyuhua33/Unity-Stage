using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class StageBreakaway : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Collider2D[] surfaces;
        [SerializeField, Min(0.1f)] private float warningSeconds = 0.7f;
        [SerializeField, Tooltip("Cancel the warning if the player jumps or steps off.")]
        private bool requireContinuousContact;
        [SerializeField, Min(0f), Tooltip("Seconds after dropping before the surface returns. Zero waits for a stage reset.")]
        private float restoreSeconds;
        [SerializeField] private Sprite[] breakFrames = Array.Empty<Sprite>();
        [SerializeField, Min(1f)] private float framesPerSecond = 12f;
        [SerializeField] private UnityEvent onSteppedOn = new();
        [SerializeField] private UnityEvent onReset = new();

        private Coroutine breaking;
        private Sprite intactSprite;
        private Vector3 visualHome;
        private Rigidbody2D rider;
        private readonly List<ContactPoint2D> riderContacts = new(8);
        private readonly List<Collider2D> restoreOverlaps = new(4);
        private ContactFilter2D restoreFilter;

        private void Awake()
        {
            intactSprite = visual.sprite;
            visualHome = visual.transform.localPosition;
            restoreFilter.useTriggers = false;
        }

        private void OnDisable()
        {
            if (restoreSeconds > 0f && breaking != null)
            {
                StopCoroutine(breaking);
                RestoreState();
            }
        }

        private void OnCollisionEnter2D(Collision2D collision) => CheckForRider(collision);
        private void OnCollisionStay2D(Collision2D collision) => CheckForRider(collision);

        private void CheckForRider(Collision2D collision)
        {
            if (breaking != null || collision.rigidbody == null ||
                !collision.rigidbody.TryGetComponent<PlatformerMotor>(out _))
                return;

            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.y > -0.6f)
                    continue;

                rider = collision.rigidbody;
                onSteppedOn.Invoke();
                breaking = StartCoroutine(Break());
                return;
            }
        }

        private IEnumerator Break()
        {
            for (float elapsed = 0f; elapsed < warningSeconds; elapsed += Time.deltaTime)
            {
                float shake = Mathf.Sin(elapsed * 85f) * 0.035f;
                visual.transform.localPosition = visualHome + Vector3.right * shake;
                yield return null;
                if (requireContinuousContact && !IsRiderSupported())
                {
                    RestoreState();
                    onReset.Invoke();
                    yield break;
                }
            }

            double restoreAt = Time.timeAsDouble + restoreSeconds;
            foreach (Collider2D surface in surfaces)
                surface.enabled = false;

            visual.transform.localPosition = visualHome;
            if (breakFrames.Length == 0)
            {
                for (float elapsed = 0f; elapsed < 0.35f; elapsed += Time.deltaTime)
                {
                    visual.transform.localPosition = visualHome + Vector3.down * (elapsed * elapsed * 7f);
                    yield return null;
                }
            }
            else
            {
                foreach (Sprite frame in breakFrames)
                {
                    visual.sprite = frame;
                    yield return new WaitForSeconds(1f / framesPerSecond);
                }
            }

            visual.enabled = false;
            if (restoreSeconds <= 0f)
                yield break;

            while (Time.timeAsDouble < restoreAt || IsReturnSpaceOccupied())
                yield return null;

            RestoreState();
            onReset.Invoke();
        }

        private bool IsRiderSupported()
        {
            if (rider == null || !rider.simulated)
                return false;

            rider.GetContacts(riderContacts);
            foreach (ContactPoint2D contact in riderContacts)
            {
                if (contact.normal.y < 0.6f)
                    continue;

                Collider2D support = contact.collider.attachedRigidbody == rider
                    ? contact.otherCollider
                    : contact.collider;
                if (Array.IndexOf(surfaces, support) >= 0)
                    return true;
            }

            return false;
        }

        private bool IsReturnSpaceOccupied()
        {
            foreach (Collider2D surface in surfaces)
            {
                if (surface is not BoxCollider2D box)
                    continue;

                Vector3 scale = box.transform.lossyScale;
                Vector2 size = Vector2.Scale(box.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
                Physics2D.OverlapBox(box.transform.TransformPoint(box.offset), size, box.transform.eulerAngles.z,
                    restoreFilter, restoreOverlaps);
                foreach (Collider2D overlap in restoreOverlaps)
                {
                    if (overlap.attachedRigidbody != null &&
                        overlap.attachedRigidbody.TryGetComponent<PlatformerMotor>(out _))
                        return true;
                }
            }

            return false;
        }

        public void ResetObstacle()
        {
            if (breaking != null)
                StopCoroutine(breaking);

            RestoreState();
            onReset.Invoke();
        }

        private void RestoreState()
        {
            breaking = null;
            rider = null;
            visual.sprite = intactSprite;
            visual.transform.localPosition = visualHome;
            visual.enabled = true;
            foreach (Collider2D surface in surfaces)
                surface.enabled = true;
        }
    }
}
