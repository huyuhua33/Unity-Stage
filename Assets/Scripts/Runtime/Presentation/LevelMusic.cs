using OverMyDeadBody.Abilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody
{
    // Four layers on one music object: B (normal) and A (story/dialogue), each in a sober and a drunk take.
    // All layers loop together and only their volumes move. The first music object of a session survives scene loads,
    // so going from one day to the next never restarts the music; later copies in new scenes remove themselves.
    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class LevelMusic : MonoBehaviour
    {
        [SerializeField] private AudioClip normalSober, normalDrunk, storySober, storyDrunk;
        [SerializeField, Min(0.01f)] private float fadeSeconds = 1.2f;
        [Header("Beat grid, so B and A swap on a beat")]
        [SerializeField] private float normalBpm = 92.004f;
        [SerializeField] private float normalFirstBeat = 0.221f;
        [SerializeField] private float storyBpm = 99.986f;
        [SerializeField] private float storyFirstBeat = 0.398f;
        [Header("Pause and death")]
        [SerializeField, Range(0f, 1f)] private float pausedVolume = 0.55f;
        [SerializeField] private float pausedCutoff = 900f;

        private const float SnapSeconds = 0.3f, OpenCutoff = 22000f, MinLead = 0.06f;
        private static LevelMusic current;
        private static float duckLevel = 1f, duckUntil;

        private AudioSource[] layers; // 0 normal sober, 1 normal drunk, 2 story sober, 3 story drunk
        private AudioLowPassFilter[] filters;
        private readonly float[] weight = new float[4];
        private float volume, awakeTime, nextLookup, switchAt = -1f, duck = 1f, pause = 0f;
        private bool storyTarget;
        private CharacterAbilityController character;
        private NarrativePlayer[] narrators;
        private IntroStage intro;

        public bool Story { get; private set; }
        public bool Drunk { get; private set; }
        public float Weight(int layer) => weight[layer];
        public float Duck01 => duck;
        public float Muffle01 => pause;
        public AudioSource Layer(int i) => layers[i];
        public static LevelMusic Current => current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { current = null; duckLevel = 1f; duckUntil = 0f; }

        // Lowers the music to `level` (0…1) for `seconds`, then lets it come back. Used for deaths and the level-clear jingle.
        public static void Duck(float level, float seconds)
        {
            if (current == null) return;
            duckLevel = Mathf.Min(Time.unscaledTime < duckUntil ? duckLevel : 1f, Mathf.Clamp01(level));
            duckUntil = Mathf.Max(duckUntil, Time.unscaledTime + seconds);
        }

        private void Awake()
        {
            var template = GetComponent<AudioSource>();
            template.playOnAwake = false; template.Stop(); template.enabled = false;
            if (current != null && current != this) { Destroy(gameObject); return; } // Keep the music that is already playing.
            current = this;
            if (transform.parent != null) transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            volume = template.volume; awakeTime = Time.unscaledTime;
            var clips = new[] { normalSober, normalDrunk, storySober, storyDrunk };
            layers = new AudioSource[4]; filters = new AudioLowPassFilter[4];
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Layer " + i) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.clip = clips[i] != null ? clips[i] : template.clip; s.loop = true; s.playOnAwake = false; s.ignoreListenerPause = true;
                s.outputAudioMixerGroup = template.outputAudioMixerGroup; s.spatialBlend = 0f; s.dopplerLevel = 0f; s.priority = template.priority;
                s.volume = 0f;
                layers[i] = s;
                filters[i] = go.AddComponent<AudioLowPassFilter>(); filters[i].cutoffFrequency = OpenCutoff;
            }
            weight[0] = 1f; Apply();
            layers[0].Play(); layers[1].Play(); // The drunk take follows the sober one sample for sample.
        }

        private void OnDestroy()
        {
            if (current != this) return;
            current = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            character = null; narrators = null; intro = null; nextLookup = 0f;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextLookup) Lookup();
            bool story = false;
            if (narrators != null) foreach (var n in narrators) if (n != null && n.isActiveAndEnabled && n.IsPlaying) { story = true; break; }
            if (intro != null && intro.CurrentPhase == IntroStage.Phase.Intro) story = true;
            Drunk = character != null && character.isActiveAndEnabled && character.WorldGrade > 0;

            bool snap = Time.unscaledTime - awakeTime < SnapSeconds;
            if (story != storyTarget)
            {
                storyTarget = story;
                if (snap) { if (story) StartStoryNow(); switchAt = -1f; Story = story; }
                else switchAt = Time.unscaledTime + (story ? ScheduleStory() : ScheduleNormal());
            }
            if (switchAt >= 0f && Time.unscaledTime >= switchAt) { Story = storyTarget; switchAt = -1f; }

            int target = (Story ? 2 : 0) + (Drunk ? 1 : 0);
            float step = snap ? 1f : Time.unscaledDeltaTime / fadeSeconds;
            for (int i = 0; i < 4; i++) weight[i] = Mathf.MoveTowards(weight[i], i == target ? 1f : 0f, step);

            // Death or level clear: drop fast, recover gently.
            float duckTarget = Time.unscaledTime < duckUntil ? duckLevel : 1f;
            duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime / (duckTarget < duck ? 0.08f : 0.6f));
            // Pause menu: quieter and muffled, as if behind a door.
            pause = Mathf.MoveTowards(pause, SimpleGameMenu.AnyOpen ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
            float cutoff = Mathf.Lerp(OpenCutoff, pausedCutoff, Mathf.SmoothStep(0f, 1f, pause));
            for (int i = 0; i < 4; i++) filters[i].cutoffFrequency = cutoff;
            Apply();
            if (!Story && switchAt < 0f && weight[2] <= 0f && weight[3] <= 0f && layers[2].isPlaying) { layers[2].Stop(); layers[3].Stop(); }
        }

        private void StartStoryNow()
        {
            if (layers[2].isPlaying) return;
            layers[2].time = layers[3].time = 0f;
            layers[2].Play(); layers[3].Play();
        }

        // Starts the story theme on B's next beat, with A's own first beat landing exactly there. Returns the wait in seconds.
        private float ScheduleStory()
        {
            if (layers[2].isPlaying) return 0f; // Still fading out: just turn it back up.
            float wait = UntilBeat(layers[0], normalBpm, normalFirstBeat);
            float start = Mathf.Min(storyFirstBeat, layers[2].clip.length - 0.01f);
            double at = AudioSettings.dspTime + wait;
            for (int i = 2; i < 4; i++) { layers[i].time = start; layers[i].PlayScheduled(at); }
            return wait;
        }

        // B kept running silently; move it so one of its beats lands on A's next beat, then fade across there.
        private float ScheduleNormal()
        {
            if (!layers[2].isPlaying) return 0f;
            float wait = UntilBeat(layers[2], storyBpm, storyFirstBeat);
            float period = 60f / normalBpm, length = layers[0].clip.length;
            float then = layers[0].time + wait;
            float beat = normalFirstBeat + Mathf.Round((then - normalFirstBeat) / period) * period;
            float t = Mathf.Repeat(beat - wait, length);
            int samples = Mathf.Clamp(Mathf.RoundToInt(t * layers[0].clip.frequency), 0, layers[0].clip.samples - 1);
            layers[0].timeSamples = layers[1].timeSamples = samples;
            return wait;
        }

        private static float UntilBeat(AudioSource s, float bpm, float firstBeat)
        {
            if (s == null || !s.isPlaying || s.clip == null) return 0f;
            float period = 60f / bpm, t = s.time;
            float next = firstBeat + Mathf.Ceil((t - firstBeat) / period) * period;
            float wait = next - t;
            if (wait < MinLead) wait += period;
            return wait;
        }

        private void Lookup()
        {
            nextLookup = Time.unscaledTime + 1f;
            var scene = SceneManager.GetActiveScene();
            if (character == null) character = LevelWorldState.FindSceneCharacter(scene);
            narrators = FindObjectsByType<NarrativePlayer>(FindObjectsInactive.Exclude);
            if (intro == null) intro = FindAnyObjectByType<IntroStage>();
        }

        // Equal-power so a crossfade never dips in loudness.
        private void Apply()
        {
            float master = volume * duck * Mathf.Lerp(1f, pausedVolume, pause);
            for (int i = 0; i < 4; i++) layers[i].volume = master * Mathf.Sin(weight[i] * Mathf.PI * 0.5f);
        }
    }
}
