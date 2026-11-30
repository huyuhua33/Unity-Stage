using UnityEngine;

namespace OverMyDeadBody
{
    // Sofa: landing on top throws the runner up. Heights are in units, so the result does not depend on gravity.
    [DisallowMultipleComponent]
    public sealed class Day3Bounce : MonoBehaviour, IBounceSurface
    {
        // Prototype: at least 900 px/s, at most 1150 px/s against 2000 px/s² gravity, i.e. 202 px and 331 px high.
        [SerializeField, Min(0f), Tooltip("Lowest bounce height, in units (202 px / 64).")]
        private float minHeight = 3.16f;
        [SerializeField, Min(0f), Tooltip("Highest bounce height, in units (331 px / 64).")]
        private float maxHeight = 5.17f;
        [SerializeField, Min(0f), Tooltip("Share of the landing speed kept, so a long drop bounces higher.")]
        private float keep = 1.2f;
        [SerializeField] private StageSpriteLoop animationFrames;

        public float BounceSpeed(float landingSpeed, float gravity) =>
            Mathf.Clamp(landingSpeed * keep, Mathf.Sqrt(2f * gravity * minHeight), Mathf.Sqrt(2f * gravity * maxHeight));
        public void OnBounced()
        {
            if (animationFrames != null)
                animationFrames.PlayOnce();
            Day3Sfx.Play("bounce");
        }

        public void ResetVisual()
        {
            if (animationFrames != null)
                animationFrames.SetLoopPlaying(false);
        }

        // The PlatformerMotor bounces itself on landing (IBounceSurface); other bodies use the collision.
        private void OnCollisionEnter2D(Collision2D collision)
        {
            Rigidbody2D rider = collision.rigidbody;
            if (rider == null || rider.TryGetComponent<PlatformerMotor>(out _) || !FromAbove(collision))
                return;

            float gravity = Mathf.Abs(Physics2D.gravity.y * rider.gravityScale);
            float slowest = Mathf.Sqrt(2f * gravity * minHeight);
            float fastest = Mathf.Sqrt(2f * gravity * maxHeight);
            Vector2 velocity = rider.linearVelocity;
            velocity.y = Mathf.Clamp(Mathf.Abs(collision.relativeVelocity.y) * keep, slowest, fastest);
            rider.linearVelocity = velocity;
            OnBounced();
        }

        private static bool FromAbove(Collision2D collision)
        {
            for (int i = 0; i < collision.contactCount; i++)
                if (collision.GetContact(i).normal.y <= -0.6f)
                    return true;
            return false;
        }
    }
}
