using UnityEngine;

namespace OverMyDeadBody
{
    // 小仔 2026-12-04: the runner respawns at once; this stand-in plays the death animation where it died, then fades out.
    // Visual only: no collider, no body, nothing in the level reacts to it.
    [DisallowMultipleComponent]
    public sealed class DeathCorpse : MonoBehaviour
    {
        private const float FadeSeconds = 0.35f, MaxSeconds = 4f; // MaxSeconds: safety cap while the animation plays
        private SpriteRenderer sprite;
        private Animator animator;
        private int stateId;
        private float holdUntil, fadeFrom = -1f;
        private Color tint;

        internal static DeathCorpse Spawn(SpriteRenderer source, Animator sourceAnimator, int stateId, int hazard, float seconds)
        {
            var go = new GameObject("Death Corpse");
            Transform from = source.transform;
            // Parent rotation: drops RunnerSquash's run lean so the corpse lies straight.
            go.transform.SetPositionAndRotation(from.position, from.parent != null ? from.parent.rotation : from.rotation);
            go.transform.localScale = from.lossyScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = source.sprite; sr.sharedMaterial = source.sharedMaterial; sr.color = source.color; sr.flipX = source.flipX; sr.flipY = source.flipY;
            sr.sortingLayerID = source.sortingLayerID; sr.sortingOrder = source.sortingOrder - 1; // the respawned runner draws on top
            if (source.TryGetComponent(out RunnerPalette palette)) go.AddComponent<RunnerPalette>().CopyFrom(palette, palette.CurrentGrade);
            var c = go.AddComponent<DeathCorpse>();
            c.sprite = sr; c.tint = sr.color; c.stateId = stateId; c.holdUntil = Time.time + Mathf.Max(0.05f, seconds);
            if (sourceAnimator != null && sourceAnimator.runtimeAnimatorController != null && stateId != 0)
            {
                var a = go.AddComponent<Animator>();
                a.runtimeAnimatorController = sourceAnimator.runtimeAnimatorController;
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // Death states only leave when Hazard returns to 0, so holding it keeps the last frame.
                a.SetInteger("Hazard", hazard);
                if (a.HasState(0, stateId)) { a.Play(stateId, 0, 0f); c.holdUntil = Time.time + MaxSeconds; }
                c.animator = a;
            }
            return c;
        }

        private void Update()
        {
            if (fadeFrom < 0f)
            {
                bool done = Time.time >= holdUntil;
                if (!done && animator != null && animator.isInitialized)
                {
                    AnimatorStateInfo s = animator.GetCurrentAnimatorStateInfo(0);
                    done = s.fullPathHash == stateId && s.normalizedTime >= 1f;
                }
                if (!done) return;
                if (animator != null) animator.enabled = false; // freeze on the last frame
                fadeFrom = Time.time;
            }
            float k = 1f - (Time.time - fadeFrom) / FadeSeconds;
            if (k <= 0f) { Destroy(gameObject); return; }
            sprite.color = new Color(tint.r, tint.g, tint.b, tint.a * k);
        }
    }
}
