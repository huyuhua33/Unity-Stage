using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using UnityEngine;

// Observe the real Animator without setting its time, movement, pose or facing.
public static class ObserveDrunk
{
    public static async Task<string> Run()
    {
        Application.runInBackground = true;
        Object.FindAnyObjectByType<PlatformerMotor>().Respawn(new Vector2(14.2f, 2.02f));
        var visual = GameObject.Find("Drunk").transform.Find("Visual");
        var renderer = visual.GetComponent<SpriteRenderer>();
        var frames = new HashSet<Sprite>();
        var pauses = new List<string>();
        var pauseSamples = new List<(float time, Sprite frame)>();
        float began = Time.time, previousTime = began, previousX = visual.localPosition.x;
        float minX = previousX, maxX = previousX, minAngle = 0f, maxAngle = 0f, peakSpeed = 0f;
        float pausedAt = -1f;
        bool right = false, left = false;
        int changesWhileResting = 0;
        while (Time.time - began < 22f)
        {
            await Task.Delay(80);
            float now = Time.time, x = visual.localPosition.x;
            float speed = (x - previousX) / Mathf.Max(now - previousTime, 0.001f);
            peakSpeed = Mathf.Max(peakSpeed, Mathf.Abs(speed));
            minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
            float angle = Mathf.DeltaAngle(0f, visual.localEulerAngles.z);
            minAngle = Mathf.Min(minAngle, angle); maxAngle = Mathf.Max(maxAngle, angle);
            frames.Add(renderer.sprite);
            right |= speed > 0.1f && !renderer.flipX;
            left |= speed < -0.1f && renderer.flipX;
            if (Mathf.Abs(speed) < 0.002f)
            {
                if (pausedAt < 0f) { pausedAt = now; pauseSamples.Clear(); }
                pauseSamples.Add((now, renderer.sprite));
            }
            else if (pausedAt >= 0f)
            {
                if (now - pausedAt > 0.6f)
                {
                    pauses.Add((now - pausedAt).ToString("F2") + "s");
                    // Exclude the boundary samples where a foot pose can lead tiny eased movement.
                    int poses = pauseSamples.Where(p => p.time > pausedAt + 0.2f && p.time < now - 0.2f)
                        .Select(p => p.frame).Distinct().Count();
                    changesWhileResting += Mathf.Max(0, poses - 1);
                }
                pausedAt = -1f;
            }
            previousX = x; previousTime = now;
        }
        string result = $"Observed 22 seconds of native Animator playback.\n" +
            $"Local travel range: {minX:F2} to {maxX:F2}; peak speed: {peakSpeed:F2} units/s.\n" +
            $"Observed complete pauses: {string.Join(", ", pauses)}.\n" +
            $"Walking sprite changes inside pause interiors: {changesWhileResting}.\n" +
            $"Rightward and leftward travel face correctly: {right}, {left}.\n" +
            $"Sway range: {minAngle:F2} to {maxAngle:F2} degrees; distinct walking frames: {frames.Count}.";
        File.WriteAllText("verification/day2-npcs/drunk-movement-observation.txt", result);
        return result;
    }
}
