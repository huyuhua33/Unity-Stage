using System;
using System.Collections.Generic;
using DG.Tweening;
using UniRx;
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
        [SerializeField, Tooltip("Split the carton into pieces instead of dropping it whole.")]
        private bool crumbleIntoPieces;
        [SerializeField, Min(1f)] private float framesPerSecond = 12f;
        [SerializeField] private UnityEvent onSteppedOn = new();
        [SerializeField] private UnityEvent onDropped = new();
        [SerializeField] private UnityEvent onReset = new();

        private enum State { Intact, Warning, Dropping, Dropped }

        private const float ShakeFrequency = 85f;
        private const float ShakeAmplitude = 0.035f;
        private const float FallSeconds = 0.35f;
        private const float FallDistance = 7f * FallSeconds * FallSeconds;

        private readonly SerialDisposable watch = new();
        private readonly List<ContactPoint2D> riderContacts = new(8);
        private readonly List<Collider2D> restoreOverlaps = new(4);
        private ContactFilter2D restoreFilter;
        private State state;
        private Sequence sequence;
        private Sprite intactSprite;
        private Vector3 visualHome;
        private Rigidbody2D rider;
        private readonly SpriteRenderer[] pieces = new SpriteRenderer[4];
        private readonly Vector3[] pieceHomes = new Vector3[4];

        private void Awake()
        {
            intactSprite = visual.sprite;
            visualHome = visual.transform.localPosition;
            restoreFilter.useTriggers = false;
            if (crumbleIntoPieces) CreatePieces();
        }

        private void CreatePieces()
        {
            Rect rect = intactSprite.rect;
            float ppu = intactSprite.pixelsPerUnit;
            for (int i = 0; i < pieces.Length; i++)
            {
                int column = i % 2, row = i / 2;
                var fragment = new GameObject($"Carton Fragment {i + 1}");
                fragment.transform.SetParent(visual.transform, false);
                var region = new Rect(rect.x + column * rect.width / 2f, rect.y + row * rect.height / 2f,
                    rect.width / 2f, rect.height / 2f);
                var piece = fragment.AddComponent<SpriteRenderer>();
                piece.sprite = Sprite.Create(intactSprite.texture, region, Vector2.one * 0.5f, ppu);
                piece.sharedMaterial = visual.sharedMaterial;
                piece.sortingLayerID = visual.sortingLayerID;
                piece.sortingOrder = visual.sortingOrder;
                pieceHomes[i] = new Vector3(((column + 0.5f) * rect.width / 2f - intactSprite.pivot.x) / ppu,
                    ((row + 0.5f) * rect.height / 2f - intactSprite.pivot.y) / ppu, 0f);
                fragment.transform.localPosition = pieceHomes[i];
                piece.enabled = false;
                pieces[i] = piece;
            }
        }

        private void OnDestroy()
        {
            watch.Dispose();
            foreach (SpriteRenderer piece in pieces)
                if (piece != null) Destroy(piece.sprite);
        }

        private void OnDisable()
        {
            Stop();
            // A warning has no persistent result, so always undo it. A drop that waits for a
            // stage reset stays broken, but finishes cleanly instead of freezing mid-animation.
            if (state == State.Warning || restoreSeconds > 0f)
                RestoreState();
            else if (state == State.Dropping)
                SetDropped();
        }

        private void OnCollisionEnter2D(Collision2D collision) => CheckForRider(collision);
        private void OnCollisionStay2D(Collision2D collision) => CheckForRider(collision);

        private void CheckForRider(Collision2D collision)
        {
            if (state != State.Intact || collision.rigidbody == null ||
                !collision.rigidbody.TryGetComponent<PlatformerMotor>(out _))
                return;

            // A capsule brushing a stair corner while rising can produce a top-facing
            // contact normal. Wait for a landing before starting the collapse timer.
            if (collision.rigidbody.linearVelocity.y > 0.1f)
                return;

            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.y > -0.6f)
                    continue;

                rider = collision.rigidbody;
                onSteppedOn.Invoke();
                Warn();
                return;
            }
        }

        private void Warn()
        {
            state = State.Warning;
            Transform shaken = visual.transform;
            sequence = DOTween.Sequence()
                .Append(DOVirtual.Float(0f, warningSeconds, warningSeconds,
                        t => shaken.localPosition = visualHome + Vector3.right * (Mathf.Sin(t * ShakeFrequency) * ShakeAmplitude))
                    .SetEase(Ease.Linear))
                .AppendCallback(Drop)
                .SetLink(gameObject);

            if (requireContinuousContact)
                watch.Disposable = Observable.EveryUpdate()
                    .Where(_ => !IsRiderSupported())
                    .First()
                    .Subscribe(_ =>
                    {
                        Stop();
                        RestoreState();
                        onReset.Invoke();
                    });
        }

        private void Drop()
        {
            watch.Disposable = null;
            state = State.Dropping;
            double restoreAt = Time.timeAsDouble + restoreSeconds;
            foreach (Collider2D surface in surfaces)
                surface.enabled = false;

            visual.transform.localPosition = visualHome;
            onDropped.Invoke();
            sequence = DOTween.Sequence();
            if (crumbleIntoPieces)
            {
                visual.enabled = false;
                for (int i = 0; i < pieces.Length; i++)
                {
                    SpriteRenderer piece = pieces[i];
                    piece.enabled = true;
                    float direction = i % 2 == 0 ? -1f : 1f;
                    Vector3 home = pieceHomes[i];
                    sequence.Insert(0f, piece.transform.DOLocalMoveX(home.x + direction * 0.45f, FallSeconds));
                    sequence.Insert(0f, piece.transform.DOLocalMoveY(home.y - 1.1f, FallSeconds).SetEase(Ease.InQuad));
                    sequence.Insert(0f, piece.transform.DOLocalRotate(new Vector3(0f, 0f, direction * 65f), FallSeconds));
                    sequence.Insert(0f, piece.DOFade(0f, FallSeconds).SetEase(Ease.InQuad));
                }
            }
            else if (breakFrames.Length == 0)
            {
                sequence.Append(visual.transform.DOLocalMoveY(visualHome.y - FallDistance, FallSeconds).SetEase(Ease.InQuad));
            }
            else
            {
                float frameSeconds = 1f / framesPerSecond;
                foreach (Sprite frame in breakFrames)
                    sequence.AppendCallback(() => visual.sprite = frame).AppendInterval(frameSeconds);
            }

            sequence.AppendCallback(() =>
                {
                    SetDropped();
                    if (restoreSeconds > 0f)
                        WaitToRestore(restoreAt);
                })
                .SetLink(gameObject);
        }

        private void SetDropped()
        {
            state = State.Dropped;
            visual.enabled = false;
            foreach (SpriteRenderer piece in pieces)
                if (piece != null) piece.enabled = false;
            foreach (Collider2D surface in surfaces)
                surface.enabled = false;
        }

        private void WaitToRestore(double restoreAt)
        {
            watch.Disposable = Observable.EveryUpdate()
                .Where(_ => Time.timeAsDouble >= restoreAt && !IsReturnSpaceOccupied())
                .First()
                .Subscribe(_ =>
                {
                    RestoreState();
                    onReset.Invoke();
                });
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
            Stop();
            RestoreState();
            onReset.Invoke();
        }

        private void Stop()
        {
            watch.Disposable = null;
            sequence?.Kill();
            sequence = null;
        }

        private void RestoreState()
        {
            state = State.Intact;
            rider = null;
            visual.sprite = intactSprite;
            visual.transform.localPosition = visualHome;
            visual.enabled = true;
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i] == null) continue;
                pieces[i].enabled = false;
                pieces[i].color = Color.white;
                pieces[i].transform.localPosition = pieceHomes[i];
                pieces[i].transform.localRotation = Quaternion.identity;
            }
            foreach (Collider2D surface in surfaces)
                surface.enabled = true;
        }
    }
}
