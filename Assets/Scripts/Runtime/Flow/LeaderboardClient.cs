using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace OverMyDeadBody
{
    internal sealed class LeaderboardClient : MonoBehaviour
    {
        [Serializable] private sealed class Settings
        {
            public string endpoint;
            public string key;
        }

        [Serializable] private sealed class Request
        {
            public string action;
            public string key;
            public string board;
            public string round;
            public string runId;
            public string name;
            public int milliseconds;
        }

        [Serializable] internal sealed class Entry
        {
            public string name;
            public int milliseconds;
        }

        [Serializable] internal sealed class Response
        {
            public bool ok;
            public string error;
            public string board;
            public string round;
            public string roundName;
            public Entry[] entries;
        }

        [Serializable] private sealed class Outbox
        {
            public List<Request> entries = new();
        }

        private const string OutboxKey = "Leaderboard.PendingScores";
        private static LeaderboardClient instance;
        private Settings settings;
        private Outbox outbox;
        private readonly Dictionary<string, Response> boards = new();
        private Coroutine syncing;
        private float retryAt;

        public static LeaderboardClient Instance
        {
            get
            {
                if (instance != null) return instance;
                var host = new GameObject("Leaderboard Sync");
                DontDestroyOnLoad(host);
                instance = host.AddComponent<LeaderboardClient>();
                return instance;
            }
        }

        public bool IsConfigured => settings != null;
        public Response CachedBoard(string board) => boards.TryGetValue(board, out var data) ? data : null;
        public event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ResumePendingScores()
        {
            if (PlayerPrefs.HasKey(OutboxKey)) _ = Instance;
        }

        private void Awake()
        {
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "Leaderboard.json");
                // Test builds may ship the file next to the exe instead (the AppData copy still wins).
                if (!File.Exists(path) && !Application.isEditor)
                    path = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "Leaderboard.json");
                if (File.Exists(path))
                {
                    var candidate = JsonUtility.FromJson<Settings>(File.ReadAllText(path));
                    if (candidate != null && !string.IsNullOrWhiteSpace(candidate.key)
                        && Uri.TryCreate(candidate.endpoint, UriKind.Absolute, out var endpoint)
                        && endpoint.Scheme == Uri.UriSchemeHttps && endpoint.Host == "script.google.com"
                        && endpoint.AbsolutePath.EndsWith("/exec", StringComparison.Ordinal))
                        settings = candidate;
                    else Debug.LogWarning("Leaderboard.json needs a Google Apps Script /exec URL and a key.");
                }
                if (PlayerPrefs.HasKey(OutboxKey))
                    outbox = JsonUtility.FromJson<Outbox>(PlayerPrefs.GetString(OutboxKey));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Debug.LogWarning("Could not load leaderboard settings or pending scores.");
            }
            outbox ??= new Outbox();
            outbox.entries ??= new List<Request>();
        }

        public void FetchRound(Action<Response> completed)
        {
            if (IsConfigured) StartCoroutine(ReadRound(completed));
            else completed(new Response { error = "unconfigured" });
        }

        private IEnumerator ReadRound(Action<Response> completed)
        {
            Response result = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (attempt > 0) yield return new WaitForSecondsRealtime(1f);
                yield return Send(new Request { action = "round" }, response => result = response);
                if (result.error != "network" && result.error != "busy") break;
            }
            completed(result);
            Changed?.Invoke();
        }
        public void FetchBoard(string board, Action<Response> completed)
        {
            if (!IsConfigured)
            {
                completed(new Response { error = "unconfigured" });
                return;
            }

            StartCoroutine(Send(new Request { action = "list", board = board }, response =>
            {
                if (response.ok && (response.board ?? LeaderboardRun.Exhibition) != board)
                    response = new Response { error = "version" };
                if (response.ok) boards[board] = response;
                completed(response);
            }));
        }

        public bool IsPending(string id) => outbox.entries.Exists(entry => entry.runId == id);

        public void Queue(LeaderboardRun.Result score, string name)
        {
            if (!IsPending(score.Id))
            {
                outbox.entries.Add(new Request
                {
                    action = "submit",
                    board = score.Board,
                    round = score.Round,
                    runId = score.Id,
                    name = name,
                    milliseconds = score.Milliseconds
                });
                Save();
            }
            score.RegisteredName = name;
            retryAt = 0f;
            Changed?.Invoke();
        }

        private void Save()
        {
            if (outbox.entries.Count == 0) PlayerPrefs.DeleteKey(OutboxKey);
            else PlayerPrefs.SetString(OutboxKey, JsonUtility.ToJson(outbox));
            PlayerPrefs.Save();
        }

        private void Update()
        {
            if (IsConfigured && outbox.entries.Count > 0 && syncing == null && Time.unscaledTime >= retryAt)
                syncing = StartCoroutine(Sync());
        }

        private IEnumerator Sync()
        {
            foreach (Request entry in outbox.entries.ToArray())
            {
                yield return Send(entry, response =>
                {
                    if (!response.ok) return;
                    outbox.entries.Remove(entry);
                    Save();
                    Changed?.Invoke();
                });
            }
            retryAt = Time.unscaledTime + 15f;
            syncing = null;
        }

        private IEnumerator Send(Request payload, Action<Response> completed)
        {
            // Keep connection settings out of the persisted outbox.
            payload.key = settings.key;
            byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
            payload.key = null;
            using var request = new UnityWebRequest(settings.endpoint, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(json),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 12,
                redirectLimit = 5
            };
            request.SetRequestHeader("Content-Type", "text/plain; charset=utf-8");
            yield return request.SendWebRequest();

            Response response = null;
            if (request.result == UnityWebRequest.Result.Success)
            {
                try { response = JsonUtility.FromJson<Response>(request.downloadHandler.text); }
                catch (ArgumentException) { }
            }
            completed(response ?? new Response { error = "network" });
        }
    }
}
