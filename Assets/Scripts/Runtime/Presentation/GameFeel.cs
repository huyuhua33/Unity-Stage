using System.Collections;
using OverMyDeadBody.Abilities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody
{
    // Global hit-stop, camera shake and drunk sway. Camera offsets exist only while the main camera renders, so camera controllers never see them.
    public sealed class GameFeel : MonoBehaviour
    {
        private const string ReducedMotionKey = "OMDB.ReducedMotion";
        public static bool ReducedMotion { get; private set; }
        public static void SetReducedMotion(bool value)
        {
            ReducedMotion = value;
            PlayerPrefs.SetInt(ReducedMotionKey, value ? 1 : 0);
            PlayerPrefs.Save();
            if (value) { shakeLeft = 0f; DrunkAmount = 0f; }
        }

        public static bool ShakeEnabled = true;
        public static bool DrunkSwayEnabled = true;
        public static bool RumbleEnabled = true;
        private static float rumbleLow, rumbleHigh, rumbleLeft;
        private static Gamepad rumbling;
        private const float SwayDegrees = 0.7f, SwayDrift = 0.035f, DrunkVignette = 0.22f, SwayBlendSeconds = 0.6f, SwayZoom = 0.035f;
        public static float DrunkAmount { get; private set; } // 0 sober … 1 at the day's highest grade.
        public static bool HitStopping { get; private set; }
        public static float ScaleBeforeHitStop { get; private set; } = 1f;

        private static GameFeel host;
        private static float shakeAmp, shakeLeft, shakeLength;
        // The camera's own pose before this frame's offsets; restored absolutely so nothing can accumulate.
        private static Vector3 basePosition;
        private static Quaternion baseRotation;
        private static float baseSize;
        private static Camera shaken;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { ReducedMotion = PlayerPrefs.GetInt(ReducedMotionKey, 0) != 0; host = null; HitStopping = false; ScaleBeforeHitStop = 1f; shakeAmp = shakeLeft = shakeLength = 0f; shaken = null; DrunkAmount = 0f; rumbleLeft = 0f; rumbling = null; pulseLeft = 0f; zoomLeft = 0f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            Host();
            // A DontSave object outlives Play mode in the Editor; without this it would keep moving edit-mode cameras, which then get saved into scenes.
            Application.quitting -= Shutdown; Application.quitting += Shutdown;
        }

        private static void Shutdown() { StopRumble(); if (host != null) { Restore(); Destroy(host.gameObject); } host = null; }

        private CharacterAbilityController character;
        private Scene characterScene;
        private float nextLookup;
        private Vignette vignette;
        private ChromaticAberration chroma;
        private static readonly Color DrunkTint = new(0.16f, 0.04f, 0.2f);
        private static float pulseChroma, pulseVignette, pulseLeft, pulseLength;
        private static Color pulseTint;

        // A short full-screen kick: colour fringing plus a tinted vignette that fades out. Adds no delay to play.
        public static void Pulse(float chromatic, float vignetteBoost, Color tint, float seconds)
        {
            if (ReducedMotion || seconds <= 0f) return;
            Host();
            pulseChroma = chromatic; pulseVignette = vignetteBoost; pulseTint = tint; pulseLeft = pulseLength = seconds;
        }
        // A quick push-in of the camera that eases back out. Only ever zooms in, so the view never shows past the room.
        private static float zoomAmp, zoomLeft, zoomLength;
        public static void ZoomPunch(float amount, float seconds)
        {
            if (ReducedMotion || seconds <= 0f) return;
            Host(); zoomAmp = Mathf.Clamp(amount, 0f, 0.15f); zoomLeft = zoomLength = seconds;
        }
        private static readonly Color ToDrunk = new(0.55f, 0.16f, 0.75f), ToSober = new(0.10f, 0.45f, 0.55f);
        private int lastWorld;
        private void OnWorld(int grade)
        {
            if (grade != lastWorld && Time.timeSinceLevelLoad > 0.5f) { Pulse(0.9f, 0.16f, grade > lastWorld ? ToDrunk : ToSober, 0.32f); Rumble(0.3f, 0.3f, 0.12f); }
            lastWorld = grade;
        }

        private static GameFeel Host()
        {
            if (host != null) return host;
            var go = new GameObject("GameFeel") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            return host = go.AddComponent<GameFeel>();
        }

        public static void Shake(float amplitude, float seconds)
        {
            if (ReducedMotion || !ShakeEnabled || amplitude <= 0f || seconds <= 0f) return;
            Host();
            if (shakeLeft > 0f && shakeAmp * shakeLeft / shakeLength > amplitude) return; // A stronger shake is still running.
            shakeAmp = amplitude; shakeLeft = shakeLength = seconds;
            Rumble(Mathf.Clamp01(amplitude * 3.5f), Mathf.Clamp01(amplitude * 2f), Mathf.Min(seconds, 0.25f));
        }

        // Gamepad vibration (low = heavy motor, high = light motor, 0..1). Does nothing on keyboard. A weaker request never cuts a stronger one short.
        public static void Rumble(float low, float high, float seconds)
        {
            if (!RumbleEnabled || ReducedMotion || seconds <= 0f || Gamepad.current == null) return;
            Host();
            if (rumbleLeft > 0f && rumbleLow + rumbleHigh > low + high) return;
            if (rumbling != null && rumbling != Gamepad.current) StopRumble();
            rumbling = Gamepad.current; rumbleLow = low; rumbleHigh = high; rumbleLeft = seconds;
            rumbling.SetMotorSpeeds(low, high);
        }

        private static void StopRumble()
        {
            if (rumbling != null && rumbling.added) rumbling.SetMotorSpeeds(0f, 0f);
            rumbling = null; rumbleLeft = 0f;
        }

        // Small reactions to what the player character does. Presentation only.
        private void OnFx(AbilityFxEvent e)
        {
            switch (e.Cue)
            {
                case AbilityFxCues.Fart: Shake(0.07f, 0.14f); Rumble(0.55f, 0.35f, 0.14f); break;
                case AbilityFxCues.Ascend: Shake(0.12f, 0.2f); ZoomPunch(0.03f, 0.3f); break;
                case AbilityFxCues.Throw: case AbilityFxCues.Charge: Rumble(0.35f, 0.5f, 0.12f); break;
                case AbilityFxCues.Impact: Rumble(0.6f, 0.6f, 0.12f); break;
                case AbilityFxCues.BodyLeave: case AbilityFxCues.BodyRecall: Rumble(0.15f, 0.35f, 0.08f); break;
            }
        }
        private int lastGrade;
        private void OnGrade(int grade)
        {
            // Picking up a drink: a soft flash and a buzz. No freeze: Day5's throw slow-motion takes Time.timeScale in the
            // same physics step (a bottle next to a body), remembered the frozen 0 and left the game stuck there.
            if (grade > lastGrade && Time.timeSinceLevelLoad > 0.5f) { Pulse(0.35f, 0.05f, new Color(0.9f, 0.75f, 0.2f), 0.18f); Rumble(0.2f, 0.6f, 0.1f); }
            lastGrade = grade;
        }
        private void Bind(CharacterAbilityController next)
        {
            if (character != null) { character.FxRequested -= OnFx; character.GradeChanged -= OnGrade; character.WorldStageChanged -= OnWorld; }
            character = next;
            if (character != null) { character.FxRequested += OnFx; character.GradeChanged += OnGrade; character.WorldStageChanged += OnWorld; lastGrade = character.Grade; lastWorld = character.WorldGrade; }
        }
        private void OnDestroy() { Bind(null); StopRumble(); }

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
        private void Update()
        {
            if (shakeLeft > 0f) shakeLeft = Mathf.Max(0f, shakeLeft - Time.unscaledDeltaTime);
            if (zoomLeft > 0f) zoomLeft = Mathf.Max(0f, zoomLeft - Time.unscaledDeltaTime);
            if (rumbleLeft > 0f) { rumbleLeft -= Time.unscaledDeltaTime; if (rumbleLeft <= 0f || SimpleGameMenu.AnyOpen) StopRumble(); }
            Scene active = SceneManager.GetActiveScene();
            if ((character == null || characterScene != active) && Time.unscaledTime >= nextLookup)
            {
                Bind(LevelWorldState.FindSceneCharacter(active)); characterScene = active; nextLookup = Time.unscaledTime + 1f;
            }
            float target = !ReducedMotion && DrunkSwayEnabled && character != null && character.isActiveAndEnabled && character.MaximumGrade > 0 ? (float)character.Grade / character.MaximumGrade : 0f;
            DrunkAmount = Mathf.MoveTowards(DrunkAmount, target, Time.unscaledDeltaTime / SwayBlendSeconds);
            float k = 0f;
            if (pulseLeft > 0f) { pulseLeft = Mathf.Max(0f, pulseLeft - Time.unscaledDeltaTime); k = pulseLeft / pulseLength; k *= k; }
            if (DrunkAmount > 0f || k > 0f || vignette != null)
            {
                Vignette().intensity.value = DrunkVignette * DrunkAmount + pulseVignette * k;
                vignette.color.value = Color.Lerp(DrunkTint, pulseTint, k);
                chroma.intensity.value = pulseChroma * k;
            }
        }

        private Vignette Vignette()
        {
            if (vignette != null) return vignette;
            var go = new GameObject("Drunk Vignette Volume") { hideFlags = HideFlags.DontSave, layer = 0 };
            go.transform.SetParent(transform, false);
            var volume = go.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 9000f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>(); profile.hideFlags = HideFlags.DontSave;
            vignette = profile.Add<Vignette>(true);
            vignette.color.value = DrunkTint; vignette.smoothness.value = 0.45f; vignette.intensity.value = 0f;
            chroma = profile.Add<ChromaticAberration>(true); chroma.intensity.value = 0f;
            volume.sharedProfile = profile;
            return vignette;
        }

        private static void Begin(ScriptableRenderContext _, Camera cam)
        {
            if (!Application.isPlaying || cam.cameraType != CameraType.Game || cam != Camera.main) return;
            Vector3 offset = Vector3.zero; float roll = 0f;
            if (shakeLeft > 0f)
            {
                float k = shakeLeft / shakeLength, t = Time.unscaledTime * 38f;
                offset = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (2f * shakeAmp * k * k);
            }
            if (DrunkAmount > 0f)
            {
                // Two slow, unrelated sines so the sway never looks like a loop.
                float t = Time.unscaledTime;
                roll = DrunkAmount * SwayDegrees * (0.7f * Mathf.Sin(t * 0.83f) + 0.3f * Mathf.Sin(t * 1.91f + 1.3f));
                offset += DrunkAmount * SwayDrift * new Vector3(Mathf.Sin(t * 0.61f + 0.4f), 0.6f * Mathf.Sin(t * 1.07f), 0f);
            }
            float zoom = zoomLeft > 0f ? zoomAmp * (zoomLeft / zoomLength) * (zoomLeft / zoomLength) : 0f;
            if (offset == Vector3.zero && roll == 0f && zoom == 0f) return;
            Restore(); // A render that never reached End must not leave its offset behind.
            Transform tr = cam.transform;
            shaken = cam; basePosition = tr.position; baseRotation = tr.rotation; baseSize = cam.orthographicSize;
            if (cam.orthographic)
            {
                float scale = (1f - SwayZoom * DrunkAmount) * (1f - zoom);
                if (cam.TryGetComponent(out RoomCameraController roomCamera) && roomCamera.FitsRoomViewport)
                {
                    // Keep the shifted and tilted frame within the original view.
                    Vector3 localOffset = tr.InverseTransformDirection(offset);
                    float sin = Mathf.Abs(Mathf.Sin(roll * Mathf.Deg2Rad));
                    float cos = Mathf.Cos(roll * Mathf.Deg2Rad);
                    float halfWidth = baseSize * cam.aspect;
                    float fitX = (halfWidth - Mathf.Abs(localOffset.x)) / (halfWidth * cos + baseSize * sin);
                    float fitY = (baseSize - Mathf.Abs(localOffset.y)) / (baseSize * cos + halfWidth * sin);
                    scale = Mathf.Clamp(Mathf.Min(scale, fitX, fitY), 0.01f, 1f);
                }
                cam.orthographicSize = baseSize * scale;
            }
            tr.SetPositionAndRotation(basePosition + offset, Quaternion.Euler(0f, 0f, roll) * baseRotation);
        }

        private static void End(ScriptableRenderContext _, Camera cam) { if (cam == shaken) Restore(); }

        private static void Restore()
        {
            if (shaken != null)
            {
                shaken.transform.SetPositionAndRotation(basePosition, baseRotation);
                shaken.orthographicSize = baseSize;
            }
            shaken = null;
        }
    }
}
