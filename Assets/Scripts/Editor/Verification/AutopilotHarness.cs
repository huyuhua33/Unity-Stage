using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody.Editor
{
    // Plays a day with the P autopilot on and logs "[AUTO] …" lines (Logs/Editor.log): COMPLETE, DEATH or STUCK.
    public static class AutopilotHarness
    {
        [MenuItem("Over My Dead Body/Autopilot/Verify Day 1")] private static void Day1() => Run("Assets/Scenes/Day1.unity");
        [MenuItem("Over My Dead Body/Autopilot/Verify Day 2")] private static void Day2() => Run("Assets/Scenes/Day2.unity");
        [MenuItem("Over My Dead Body/Autopilot/Verify Day 3")] private static void Day3() => Run("Assets/Scenes/Day3.unity");
        [MenuItem("Over My Dead Body/Autopilot/Verify Day 4")] private static void Day4() => Run(GameStages.Path(GameStage.Day4));

        public static void Run(string scenePath, float timeScale = 2f, bool trace = false, string room = null)
        {
            if (EditorApplication.isPlaying && SceneManager.GetActiveScene().path == scenePath && string.IsNullOrEmpty(room))
            {
                StartPilot(timeScale, trace);
                return;
            }

            int stage = 0; double t0 = 0;
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            else { EditorApplication.isPlaying = true; stage = 1; }
            EditorApplication.CallbackFunction step = null;
            step = () =>
            {
                if (stage == 0 && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = true; stage = 1; return; }
                if (stage == 1 && EditorApplication.isPlaying)
                {
                    EditorSceneManager.LoadSceneInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
                    stage = 2; t0 = EditorApplication.timeSinceStartup; return;
                }
                if (stage == 2 && SceneManager.GetActiveScene().path == scenePath && EditorApplication.timeSinceStartup - t0 > 1.0)
                {
                    EditorApplication.update -= step;
                    if (!string.IsNullOrEmpty(room)) Object.FindAnyObjectByType<Day3Route>()?.EnterRoom(room);
                    StartPilot(timeScale, trace);
                    Debug.Log($"[AUTO] harness: {scenePath} x{timeScale}{(room != null ? " from " + room : "")}");
                }
            };
            EditorApplication.update += step;
        }

        private static void StartPilot(float timeScale, bool trace)
        {
            Time.timeScale = timeScale;
            Time.maximumDeltaTime = 0.25f;
            Autopilot.Trace = trace;
            Autopilot.Instance.SetActive(false);
            Autopilot.Instance.SetActive(true);
        }
    }
}
