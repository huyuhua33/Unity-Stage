using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody
{
    internal static class LeaderboardRun
    {
        public const string Exhibition = "exhibition";
        public const string Total = "total";

        internal sealed class Result
        {
            public string Id;
            public GameStage? SingleStage;
            public int Milliseconds;
            public string Round;
            public string RoundName;
            public string RegisteredName;
            public bool LoadingRound;

            public string Board => SingleStage.HasValue ? BoardFor(SingleStage.Value)
                : Round != null ? Exhibition : Total;
        }

        private static Result running;
        private static double startedAt;
        private static double? pausedAt;
        private static double pausedSeconds;
        private static bool started;
        private static bool captureFirstStage;

        public static Result Finished { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Invalidate();
            Finished = null;
        }

        public static void ClearForNewPlayer()
        {
            Invalidate();
            Finished = null;
        }

        public static void Begin(GameStage? singleStage = null)
        {
            ClearForNewPlayer();
            if (EasyModeSupplies.Enabled || PlatformerMotor.UnlimitedJumps || Autopilot.Instance?.Active == true) return;

            // A map start on Day 1 can earn both the first-stage split and the complete run.
            captureFirstStage = singleStage == GameStage.Day1;
            if (captureFirstStage) singleStage = null;
            var run = new Result
            {
                Id = Guid.NewGuid().ToString("N"),
                SingleStage = singleStage,
                LoadingRound = !singleStage.HasValue
            };
            running = run;
            SceneManager.sceneLoaded += OnSceneLoaded;
            pausedSeconds = 0;
            pausedAt = null;
            if (singleStage.HasValue) return;
            LeaderboardClient.Instance.FetchRound(response =>
            {
                run.LoadingRound = false;
                if (response.ok)
                {
                    run.Round = response.round;
                    run.RoundName = response.roundName;
                }
            });
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (scene.path != GameStages.Path(running.SingleStage ?? GameStage.Day1))
            {
                Invalidate();
                return;
            }
            startedAt = Time.realtimeSinceStartupAsDouble;
            started = true;
        }

        public static void SetPaused(bool paused)
        {
            if (!started) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (paused) pausedAt ??= now;
            else if (pausedAt.HasValue)
            {
                pausedSeconds += now - pausedAt.Value;
                pausedAt = null;
            }
        }

        public static void Invalidate()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            running = null;
            started = false;
            captureFirstStage = false;
        }

        public static Result Finish(GameStage stage)
        {
            if (!started) return null;
            double stop = pausedAt ?? Time.realtimeSinceStartupAsDouble;
            int elapsed = (int)Math.Clamp(Math.Round((stop - startedAt - pausedSeconds) * 1000), 1, int.MaxValue);
            if (captureFirstStage && stage == GameStage.Day1)
            {
                captureFirstStage = false;
                Finished = new Result { Id = Guid.NewGuid().ToString("N"), SingleStage = stage, Milliseconds = elapsed };
                return Finished;
            }
            if (stage != (running.SingleStage ?? GameStage.Day4)) return null;
            running.Milliseconds = elapsed;
            Finished = running;
            Invalidate();
            return Finished;
        }

        public static string BoardFor(GameStage stage) => stage.ToString().ToLowerInvariant();

        public static string Format(int milliseconds)
        {
            int seconds = milliseconds / 1000;
            return FormattableString.Invariant($"{seconds / 60:00}:{seconds % 60:00}.{milliseconds % 1000:000}");
        }
    }
}
