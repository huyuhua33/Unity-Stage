using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class LevelMapTravel : MonoBehaviour
    {
        private const float DepartureHoldSeconds = 0.35f;

        [Serializable]
        private struct Stop
        {
            public GameStage stage;
            public int waypoint;
        }

        [SerializeField] private UnityEngine.UI.Image runner;
        [SerializeField] private Sprite[] runFrames;
        [SerializeField] private Sprite arrivalFrame;
        [SerializeField, Min(0.01f)] private float secondsPerFrame = 0.14f;
        [SerializeField, Min(1f)] private float pixelsPerSecond = 270f;
        [SerializeField, Range(0.1f, 1f)] private float playbackSpeed = 0.7f;
        [SerializeField, Tooltip("Road centerline in map pixels from the top-left corner.")]
        private Vector2[] road;
        [SerializeField] private Stop[] stops;

        internal bool TryLocate(string origin, string destination, out int start, out int end)
        {
            start = FindStop(origin);
            end = FindStop(destination);
            return start >= 0 && end >= 0 && start != end;
        }

        private int FindStop(string scenePath)
        {
            foreach (var stop in stops)
            {
                string path = GameStages.Path(stop.stage);
                if (path == scenePath || Path.GetFileNameWithoutExtension(path) == scenePath)
                    return stop.waypoint;
            }
            return -1;
        }

        internal IEnumerator Run(int start, int end, Action departed)
        {
            var rect = runner.rectTransform;
            int step = end > start ? 1 : -1;
            var facing = new Vector3(step, 1f, 1f);
            runner.sprite = arrivalFrame;
            Place(rect, road[start]);
            rect.localScale = facing;
            runner.gameObject.SetActive(true);

            if (departed != null)
            {
                yield return new WaitForSecondsRealtime(DepartureHoldSeconds);
                departed();
            }

            double startedAt = Time.realtimeSinceStartupAsDouble;
            float elapsed = 0f;
            float distance = 0f;
            for (int index = start; index != end; index += step)
            {
                Vector2 from = road[index];
                Vector2 to = road[index + step];
                Vector2 direction = to - from;
                float length = direction.magnitude;
                // Steep parts of the road keep the last facing direction.
                if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y) * 0.55f)
                {
                    facing.x = Mathf.Sign(direction.x);
                    rect.localScale = facing;
                }

                while (distance < length)
                {
                    Place(rect, Vector2.LerpUnclamped(from, to, distance / length));
                    runner.sprite = runFrames[(int)(elapsed / secondsPerFrame) % runFrames.Length];
                    yield return null;
                    float nextElapsed = (float)((Time.realtimeSinceStartupAsDouble - startedAt) * playbackSpeed);
                    distance += (nextElapsed - elapsed) * pixelsPerSecond;
                    elapsed = nextElapsed;
                }

                distance -= length;
            }

            Place(rect, road[end]);
            runner.sprite = arrivalFrame;
            yield return new WaitForSecondsRealtime(0.24f);
        }

        internal void Hide() => runner.gameObject.SetActive(false);

        private static void Place(RectTransform rect, Vector2 point) =>
            rect.anchoredPosition = new Vector2(point.x, -point.y);
    }
}
