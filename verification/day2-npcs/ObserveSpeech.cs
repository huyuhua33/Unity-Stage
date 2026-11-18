using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using OverMyDeadBody;
using UnityEngine;

// Read-only sampling of the live UI animation; does not force its time or alpha.
public static class ObserveSpeech
{
    public static async Task<string> Run()
    {
        Application.runInBackground = true;
        Object.FindAnyObjectByType<PlatformerMotor>().Respawn(new Vector2(103f, 2.02f));
        var group = GameObject.Find("Amitabha Sister").GetComponentInChildren<CanvasGroup>(true);
        var observations = new List<string>();
        float began = Time.time;
        int last = -1;
        while (Time.time - began < 10.8f)
        {
            int state = group.alpha > 0.01f ? 1 : 0;
            if (state != last)
            {
                observations.Add((Time.time - began).ToString("F2") + "s " + (state == 1 ? "visible" : "hidden"));
                last = state;
            }
            await Task.Delay(80);
        }
        string result = string.Join("\n", observations);
        File.WriteAllText("verification/day2-npcs/speech-timing-observation.txt", result);
        return result;
    }
}
