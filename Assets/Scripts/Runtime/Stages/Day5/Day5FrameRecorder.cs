#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace OverMyDeadBody
{
    // Editor-only: records the Game view to numbered JPGs while `running` stays true (used with Day5PilotSweep).
    // Time.captureFramerate fixes the game-time step, so the frames play back at real speed: ffmpeg -framerate <fps> -i f_%05d.jpg.
    public sealed class Day5FrameRecorder : MonoBehaviour
    {
        public static int Frames;
        static GUIStyle style;
        string dir; Func<bool> running; Day3Route route;

        public static void Begin(string dir, int fps, Func<bool> running)
        {
            Directory.CreateDirectory(dir); Frames = 0;
            Time.captureFramerate = fps;
            var go = new GameObject("Day5 Frame Recorder") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            var r = go.AddComponent<Day5FrameRecorder>(); r.dir = dir; r.running = running;
        }

        IEnumerator Start()
        {
            var end = new WaitForEndOfFrame();
            while (running())
            {
                yield return end;
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(dir, $"f_{Frames++:D5}.jpg"), tex.EncodeToJPG(85));
                Destroy(tex);
            }
            Time.captureFramerate = 0;
            Debug.Log($"[REC] done {Frames} frames -> {dir}");
            Destroy(gameObject);
        }

        void OnGUI()
        {
            if (route == null) route = FindAnyObjectByType<Day3Route>();
            if (route == null) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
            GUI.color = Color.black; GUI.Label(new Rect(22, 12, 400, 40), route.CurrentRoom, style);
            GUI.color = Color.white; GUI.Label(new Rect(20, 10, 400, 40), route.CurrentRoom, style);
        }
    }
}
#endif
