using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody.Editor
{
    // Day5 P, room by room: enters each room at its start, turns the autopilot on and waits until the runner reaches the next
    // room (pass) or the time runs out (fail). Logs "[SWEEP] …" lines and a summary (Console and Logs/Editor.log).
    public static class Day5PilotSweep
    {
        [MenuItem("Over My Dead Body/Autopilot/Sweep Day 5 Rooms")] private static void Menu() => Run();

        public static string Last = "";
        public static bool Running { get; private set; }

        public static void Run(int from = 1, int to = 20, float limit = 45f, float timeScale = 3f, bool trace = false)
        {
            if (Running) return;
            Running = true; Last = "";
            var queue = new Queue<int>(); for (int i = from; i <= to; i++) queue.Enqueue(i);
            var report = new StringBuilder();
            int stage = EditorApplication.isPlaying ? 1 : 0; string room = null; float started = 0f; int deaths = 0; bool entered = false;
            Day3Route route = null; PlatformerMotor motor = null;
            void Died() => deaths++;
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
            EditorApplication.CallbackFunction step = null;
            step = () =>
            {
                if (!EditorApplication.isPlaying) { if (stage > 1) Finish(); return; }
                if (stage <= 1)
                {
                    if (SceneManager.GetActiveScene().path != Day5Builder.ScenePath) { EditorSceneManager.LoadSceneInPlayMode(Day5Builder.ScenePath, new LoadSceneParameters(LoadSceneMode.Single)); stage = 2; started = Time.realtimeSinceStartup; return; }
                    stage = 2; started = Time.realtimeSinceStartup;
                }
                if (stage == 2)
                {
                    if (SceneManager.GetActiveScene().path != Day5Builder.ScenePath || Time.realtimeSinceStartup - started < 1f || Autopilot.Instance == null) return;
                    route = Object.FindAnyObjectByType<Day3Route>(); motor = route.GetComponent<PlatformerMotor>();
                    motor.Respawned += Died;
                    Time.timeScale = timeScale; Time.maximumDeltaTime = 0.25f; Autopilot.Trace = false; Day5Pilot.Trace = trace;
                    stage = 3; room = null;
                }
                if (stage == 3)
                {
                    if (room == null)
                    {
                        if (queue.Count == 0) { Finish(); return; }
                        room = $"L4-{queue.Dequeue()}"; entered = false;
                        Autopilot.Instance.SetActive(false);
                        return;
                    }
                    // EnterRoom is ignored during a death reaction or a room transition: keep asking until it takes.
                    if (!entered)
                    {
                        if (route.CurrentRoom != room) { route.EnterRoom(room); return; }
                        entered = true; Autopilot.Instance.SetActive(true); started = Time.time; deaths = 0; return;
                    }
                    float t = Time.time - started;
                    if (route == null || SceneManager.GetActiveScene().path != Day5Builder.ScenePath) { Line($"{room} PASS (level complete) deaths {deaths}"); Finish(); return; }
                    if (route.CurrentRoom != room)
                    {
                        Line($"{room} PASS {t:F1}s deaths {deaths}"); room = null; return;
                    }
                    if (t > limit) { Line($"{room} FAIL timeout {t:F1}s deaths {deaths} | {Day5Pilot.Recent}"); room = null; }
                }
            };
            void Line(string s) { report.AppendLine(s); Debug.Log("[SWEEP] " + s); }
            void Finish()
            {
                EditorApplication.update -= step;
                if (motor != null) motor.Respawned -= Died;
                Running = false; Last = report.ToString();
                Debug.Log("[SWEEP] done\n" + Last);
                Time.timeScale = 1f;
                if (EditorApplication.isPlaying) Autopilot.Instance.SetActive(false);
            }
            EditorApplication.update += step;
        }
    }
}
