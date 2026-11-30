using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OverMyDeadBody
{
    // Owns the player's display preferences and a runtime-only exposure override.
    [DisallowMultipleComponent]
    public sealed class GameBrightness : MonoBehaviour
    {
        public const string PreferenceKey = "OMDB.Display.Brightness";
        public const string AlertPreferenceKey = "OMDB.Display.AlertBrightness";
        public const float Minimum = 0.5f, Maximum = 2f, Default = 1f;

        [SerializeField] private UnityEngine.UI.Slider slider;
        [SerializeField] private TMP_Text valueLabel;
        [SerializeField] private UnityEngine.UI.Slider alertSlider;
        [SerializeField] private TMP_Text alertValueLabel;

        private readonly struct CameraSettings
        {
            public readonly bool postProcessing;
            public readonly LayerMask volumeMask;
            public CameraSettings(UniversalAdditionalCameraData data)
            {
                postProcessing = data.renderPostProcessing;
                volumeMask = data.volumeLayerMask;
            }
        }

        private readonly Dictionary<UniversalAdditionalCameraData, CameraSettings> cameras = new();
        private Volume volume;
        private VolumeProfile profile;
        private ColorAdjustments colour;
        private bool dirty;
        public float Value { get; private set; } = Default;
        public static float AlertBrightness { get; private set; } = Default;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAlertPreference() =>
            AlertBrightness = Sanitise(PlayerPrefs.GetFloat(AlertPreferenceKey, Default));

        private void Awake()
        {
            var root = new GameObject("Brightness Volume") { hideFlags = HideFlags.DontSave, layer = 0 };
            root.transform.SetParent(transform, false);
            volume = root.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10000f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Runtime Display Brightness";
            profile.hideFlags = HideFlags.DontSave;
            colour = profile.Add<ColorAdjustments>();
            volume.sharedProfile = profile;
        }

        private void OnEnable()
        {
            Value = Sanitise(PlayerPrefs.GetFloat(PreferenceKey, Default));
            ResetAlertPreference();
            if (slider != null)
            {
                slider.minValue = -1f;
                slider.maxValue = 1f;
                slider.wholeNumbers = false;
                slider.onValueChanged.AddListener(OnSliderChanged);
            }
            if (alertSlider != null)
            {
                alertSlider.minValue = -1f;
                alertSlider.maxValue = 1f;
                alertSlider.wholeNumbers = false;
                alertSlider.onValueChanged.AddListener(OnAlertSliderChanged);
            }
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            Apply();
            ApplyAlertLabel();
        }

        private static float Sanitise(float value) => float.IsNaN(value) || float.IsInfinity(value)
            ? Default : Mathf.Clamp(value, Minimum, Maximum);

        private void OnSliderChanged(float exposure) => SetBrightness(Mathf.Pow(2f, exposure));
        private void OnAlertSliderChanged(float exposure) => SetAlertBrightness(Mathf.Pow(2f, exposure));

        public void SetAlertBrightness(float value)
        {
            value = Sanitise(value);
            if (!Mathf.Approximately(AlertBrightness, value))
            {
                AlertBrightness = value;
                PlayerPrefs.SetFloat(AlertPreferenceKey, value);
                dirty = true;
            }
            ApplyAlertLabel();
        }

        private void ApplyAlertLabel()
        {
            if (alertSlider != null) alertSlider.SetValueWithoutNotify(Mathf.Log(AlertBrightness, 2f));
            if (alertValueLabel != null) alertValueLabel.text = Mathf.RoundToInt(AlertBrightness * 100f) + "%";
        }

        public void SetBrightness(float value)
        {
            value = Sanitise(value);
            if (!Mathf.Approximately(Value, value))
            {
                Value = value;
                PlayerPrefs.SetFloat(PreferenceKey, Value);
                dirty = true;
            }
            Apply();
        }

        private void Apply()
        {
            if (colour == null || volume == null) return;
            colour.postExposure.Override(Mathf.Log(Value, 2f));
            volume.enabled = isActiveAndEnabled && !Mathf.Approximately(Value, Default);
            if (slider != null) slider.SetValueWithoutNotify(Mathf.Log(Value, 2f));
            if (valueLabel != null) valueLabel.text = Mathf.RoundToInt(Value * 100f) + "%";
            if (volume.enabled) ConfigureCamera(Camera.main);
            else RestoreCameras();
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (volume != null && volume.enabled) ConfigureCamera(camera);
        }

        private void ConfigureCamera(Camera camera)
        {
            if (camera == null || camera.cameraType != CameraType.Game || camera.gameObject.scene != gameObject.scene) return;
            // Some stages use a plain Camera; URP creates its additional data on demand.
            var data = camera.GetUniversalAdditionalCameraData();
            if (!cameras.ContainsKey(data)) cameras.Add(data, new CameraSettings(data));
            data.renderPostProcessing = true;
            data.volumeLayerMask |= 1 << volume.gameObject.layer;
        }

        private void RestoreCameras()
        {
            foreach (var pair in cameras)
            {
                if (pair.Key == null) continue;
                pair.Key.renderPostProcessing = pair.Value.postProcessing;
                pair.Key.volumeLayerMask = pair.Value.volumeMask;
            }
            cameras.Clear();
        }

        public void Save()
        {
            if (!dirty) return;
            PlayerPrefs.Save();
            dirty = false;
        }

        private void OnApplicationPause(bool paused) { if (paused) Save(); }
        private void OnApplicationQuit() => Save();

        private void OnDisable()
        {
            if (slider != null) slider.onValueChanged.RemoveListener(OnSliderChanged);
            if (alertSlider != null) alertSlider.onValueChanged.RemoveListener(OnAlertSliderChanged);
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            if (volume != null) volume.enabled = false;
            RestoreCameras();
            Save();
        }

        private void OnDestroy()
        {
            if (profile == null) return;
            foreach (var component in profile.components)
                if (component != null) Destroy(component);
            Destroy(profile);
        }
    }
}
