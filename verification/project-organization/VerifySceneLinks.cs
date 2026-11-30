using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class VerifySceneLinks
{
    private static readonly List<string> checks = new();

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        checks.Add(message);
    }

    private static async Task Until(Func<bool> ready)
    {
        double timeout = EditorApplication.timeSinceStartup + 8;
        while (!ready())
        {
            if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Scene transition timed out.");
            await Task.Delay(15);
        }
        await Task.Delay(80);
    }

    public static async Task<string> Run()
    {
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play mode first.");
        checks.Clear();
        try
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(GameStages.Path(GameStage.Intro));
            await Until(() => load.isDone);
            var intro = UnityEngine.Object.FindAnyObjectByType<IntroStage>();
            Check(intro != null && intro.CurrentPhase == IntroStage.Phase.Intro, "Opening starts its intro.");
            intro.SkipToTitle();
            Check(intro.CurrentPhase == IntroStage.Phase.Title, "Opening supports its title phase.");
            Check(intro.title.gameObject.activeSelf && intro.prompt.gameObject.activeSelf,
                "Title and press-any-key prompt appear together immediately.");
            // Exercise the same gameplay event used by title input, without relying on desktop focus.
            intro.BeginGameplay();
            await Until(() => SceneManager.GetActiveScene().name == "Day1");
            CheckGameplay("Day1");
            var progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
            progress.Respawn();
            Check(SceneManager.GetActiveScene().name == "Day1", "Respawn remains in Day1.");
            EnterExit(progress);
            await Until(() => SceneManager.GetActiveScene().name == "Day2");
            CheckGameplay("Day2");
            EnterExit(UnityEngine.Object.FindAnyObjectByType<LevelProgressController>());
            await Until(() => SceneManager.GetActiveScene().name == "Day3");
            CheckGameplay("Day3");
            progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
            progress.Complete();
            progress.Complete();
            await Until(() => SceneManager.GetActiveScene().name == "Day4");
            CheckGameplay("Day4");
            progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
            progress.Complete();
            progress.Complete();
            Check(progress.IsCompleted && SceneManager.GetActiveScene().name == "Day4", "Day4 completion stays terminal.");
            StagePlayMode.Play(GameStage.Day2);
            await Until(() => SceneManager.GetActiveScene().name == "Day2");
            CheckGameplay("Stage Launcher -> Day2");
            string report = JsonConvert.SerializeObject(new { passed = true, checks,
                limitation = "Exercises title gameplay event and physical exit callbacks, not desktop keyboard focus or F1-F4 input." }, Formatting.Indented);
            File.WriteAllText("verification/project-organization/scene-links.json", report);
            return "PASS: " + checks.Count + " scene-link checks.";
        }
        catch (Exception error)
        {
            File.WriteAllText("verification/project-organization/scene-links.json",
                JsonConvert.SerializeObject(new { passed = false, checks, error = error.ToString() }, Formatting.Indented));
            throw;
        }
    }

    private static void CheckGameplay(string label)
    {
        Check(SceneManager.sceneCount == 1 && UnityEngine.Object.FindObjectsByType<PlatformerMotor>().Length == 1 &&
            UnityEngine.Object.FindObjectsByType<RoomCameraController>().Length == 1, label + ": one scene, player and room camera.");
    }

    private static void EnterExit(LevelProgressController progress)
    {
        LevelTrigger exit = UnityEngine.Object.FindObjectsByType<LevelTrigger>()
            .First(zone => new SerializedObject(zone).FindProperty("kind").enumValueIndex == (int)LevelTrigger.Kind.Exit);
        exit.SendMessage("OnTriggerEnter2D", progress.GetComponent<BoxCollider2D>());
    }
}
