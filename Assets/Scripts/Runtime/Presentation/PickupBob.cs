using UnityEngine;

namespace OverMyDeadBody
{
    // Presentation only: a pickup's picture floats and tilts a little so it reads as "take me". Never moves the collider.
    [DisallowMultipleComponent]
    public sealed class PickupBob : MonoBehaviour
    {
        private const float Height = 0.07f, Period = 1.6f, Tilt = 5f;
        private Vector3 home; private Quaternion homeRotation; private float phase;

        public static void Attach(SpriteRenderer visual, Component owner)
        {
            if (visual == null || visual.transform == owner.transform || visual.GetComponent<PickupBob>() != null) return;
            visual.gameObject.AddComponent<PickupBob>();
        }

        private void Awake()
        {
            home = transform.localPosition; homeRotation = transform.localRotation;
            Vector3 p = transform.position; phase = Mathf.Repeat(p.x * 0.37f + p.y * 0.61f, 1f); // neighbours are out of step
        }

        private void Update()
        {
            if (GameFeel.ReducedMotion) { transform.localPosition = home; transform.localRotation = homeRotation; return; }
            float a = (Time.time / Period + phase) * Mathf.PI * 2f;
            transform.localPosition = home + Vector3.up * (Mathf.Sin(a) * Height);
            transform.localRotation = homeRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(a * 0.5f + 1f) * Tilt);
        }
    }
}
