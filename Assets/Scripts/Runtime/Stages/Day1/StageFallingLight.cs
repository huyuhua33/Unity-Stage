using DG.Tweening;
using UniRx;
using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public sealed class StageFallingLight : MonoBehaviour
    {
        [SerializeField] private PlatformerMotor player;
        [SerializeField] private Sprite[] shatterFrames;
        [SerializeField, Tooltip("Lit region from the middleground artwork. Goes dark with this tube.")]
        private SpriteRenderer backdropGlow;
        [SerializeField, Min(0.1f)] private float alertRange = 0.95f;
        [SerializeField, Min(0.1f)] private float warningSeconds = 0.55f;
        [SerializeField, Min(0.1f)] private float dropDistance = 2.15f;
        [SerializeField, Min(0.1f)] private float dropAcceleration = 25f;
        [SerializeField, Min(0.01f)] private float shatterFrameSeconds = 0.055f;

        private const float BlinkHz = 8f;

        private readonly SerialDisposable trigger = new();
        private Rigidbody2D body;
        private SpriteRenderer visual;
        private BoxCollider2D hitbox;
        private Sprite intact;
        private Vector2 home;
        private Sequence sequence;

        private void Awake()
        {
            if (TryGetComponent(out LevelTrigger zone))
                zone.HasAnimatedWarning = true;

            body = GetComponent<Rigidbody2D>();
            visual = GetComponent<SpriteRenderer>();
            hitbox = GetComponent<BoxCollider2D>();
            intact = visual.sprite;
            home = body.position;
        }

        private void OnEnable() => Arm();

        private void OnDisable()
        {
            Stop();
            Restore();
        }

        public void ResetObstacle()
        {
            Stop();
            Restore();
            if (isActiveAndEnabled)
                Arm();
        }

        private void Arm()
        {
            if (player == null)
            {
                Debug.LogWarning("StageFallingLight has no player assigned.", this);
                return;
            }

            trigger.Disposable = Observable.EveryFixedUpdate()
                .Where(_ => IsPlayerBelow())
                .First()
                .Subscribe(_ => Play());
        }

        private bool IsPlayerBelow()
        {
            Vector2 offset = player.Position - home;
            return Mathf.Abs(offset.x) < alertRange && offset.y < 0f && offset.y > -dropDistance - 0.9f;
        }

        private void Play()
        {
            // InQuad from rest is exactly constant acceleration: d = a t² / 2.
            float dropSeconds = Mathf.Sqrt(2f * dropDistance / dropAcceleration);

            sequence = DOTween.Sequence()
                .Append(DOVirtual.Float(0f, warningSeconds, warningSeconds,
                    t => SetLightVisible(Mathf.Repeat(t * BlinkHz, 1f) < 0.5f)).SetEase(Ease.Linear))
                .AppendCallback(() =>
                {
                    if (backdropGlow != null) backdropGlow.enabled = false;
                    visual.enabled = true;
                    visual.color = Color.white;
                    hitbox.enabled = true;
                })
                .Append(body.DOMoveY(home.y - dropDistance, dropSeconds).SetEase(Ease.InQuad))
                .AppendCallback(() => hitbox.enabled = false);

            foreach (Sprite frame in shatterFrames)
                sequence.AppendCallback(() => visual.sprite = frame).AppendInterval(shatterFrameSeconds);

            sequence.AppendCallback(() => visual.enabled = false)
                .SetUpdate(UpdateType.Fixed)
                .SetLink(gameObject);
        }

        private void SetLightVisible(bool lit)
        {
            visual.enabled = lit;
            if (backdropGlow != null) backdropGlow.enabled = lit;
        }

        private void Stop()
        {
            trigger.Disposable = null;
            sequence?.Kill();
            sequence = null;
        }

        private void Restore()
        {
            body.position = home;
            body.linearVelocity = Vector2.zero;
            hitbox.enabled = false;
            visual.sprite = intact;
            visual.color = Color.white;
            SetLightVisible(true);
        }
    }
}
