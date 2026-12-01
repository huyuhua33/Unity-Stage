using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace OverMyDeadBody
{
    // Global hit-stop and camera shake. Shake offsets the main camera only while it renders, so camera controllers never see it.
    public sealed class GameFeel : MonoBehaviour
    {
        public static bool ShakeEnabled = true;
        public static bool HitStopping { get; private set; }
        public static float ScaleBeforeHitStop { get; private set; } = 1f;

        private static GameFeel host;
        private static float shakeAmp, shakeLeft, shakeLength;
        private static Vector3 applied;
        private static Camera shaken;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { host = null; HitStopping = false; ScaleBeforeHitStop = 1f; shakeAmp = shakeLeft = shakeLength = 0f; applied = Vector3.zero; shaken = null; }

        private static GameFeel Host()
        {
            if (host != null) return host;
            var go = new GameObject("GameFeel") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            return host = go.AddComponent<GameFeel>();
        }

        public static void Shake(float amplitude, float seconds)
        {
            if (!ShakeEnabled || amplitude <= 0f || seconds <= 0f) return;
            Host();
            if (shakeLeft > 0f && shakeAmp * shakeLeft / shakeLength > amplitude) return; // A stronger shake is still running.
            shakeAmp = amplitude; shakeLeft = shakeLength = seconds;
        }

        // Freezes game time briefly. Skipped while paused, or when another hit-stop is running.
        public static void HitStop(float seconds)
        {
            if (seconds <= 0f || HitStopping || Time.timeScale <= 0f || SimpleGameMenu.BlocksGameplayInput) return;
            Host().StartCoroutine(Stop(seconds));
        }

        private static IEnumerator Stop(float seconds)
        {
            HitStopping = true; ScaleBeforeHitStop = Time.timeScale; Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(seconds);
            HitStopping = false;
            // The pause menu remembers ScaleBeforeHitStop and restores it on close.
            if (Time.timeScale == 0f && !SimpleGameMenu.BlocksGameplayInput) Time.timeScale = ScaleBeforeHitStop;
        }

        private void OnEnable() { RenderPipelineManager.beginCameraRendering += Begin; RenderPipelineManager.endCameraRendering += End; }
        private void OnDisable() { RenderPipelineManager.beginCameraRendering -= Begin; RenderPipelineManager.endCameraRendering -= End; Restore(); }
        private void Update() { if (shakeLeft > 0f) shakeLeft = Mathf.Max(0f, shakeLeft - Time.unscaledDeltaTime); }

        private static void Begin(ScriptableRenderContext _, Camera cam)
        {
            if (shakeLeft <= 0f || cam.cameraType != CameraType.Game || cam != Camera.main) return;
            float k = shakeLeft / shakeLength, t = Time.unscaledTime * 38f;
            applied = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (2f * shakeAmp * k * k);
            shaken = cam; cam.transform.position += applied;
        }

        private static void End(ScriptableRenderContext _, Camera cam) { if (cam == shaken) Restore(); }

        private static void Restore()
        {
            if (shaken != null) shaken.transform.position -= applied;
            shaken = null; applied = Vector3.zero;
        }
    }
}
