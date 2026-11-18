using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class VerifyIntro
{
    static readonly List<string> checks = new();

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks.Add(message);
    }

    static async Task Until(Func<bool> condition, double seconds = 12)
    {
        double deadline = EditorApplication.timeSinceStartup + seconds;
        while (!condition())
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new Exception("Timed out waiting for the intro.");
            await Task.Delay(15);
        }
    }

    static async Task Frames(int count = 2)
    {
        int first = Time.frameCount;
        await Until(() => Time.frameCount >= first + count);
    }

    static async Task<IntroStage> Load(string path)
    {
        var operation = Application.CanStreamedLevelBeLoaded(path)
            ? SceneManager.LoadSceneAsync(path)
            : UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
        await Until(() => operation.isDone);
        await Frames();
        var stage = UnityEngine.Object.FindAnyObjectByType<IntroStage>();
        stage.keyboardControl = false;
        return stage;
    }

    static void SaveFrame(IntroStage stage, string name)
    {
        var camera = stage.GetComponentInChildren<Canvas>().worldCamera;
        if (camera == null) camera = UnityEngine.Object.FindAnyObjectByType<Camera>();
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = new RenderTexture(1280, 720, 24);
        var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes("verification/intro-title-sync/" + name + ".png", pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            target.Release();
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(pixels);
        }
    }

    public static async Task<string> Run()
    {
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("Run in Play Mode.");
        checks.Clear();
        string reportPath = "verification/intro-title-sync/result.json";
        try
        {
            var stage = await Load("Assets/Scenes/IntroDemo.unity");
            int gameplayEvents = 0, titleEvents = 0;
            stage.onGameplay.AddListener(() => gameplayEvents++);
            stage.onTitle.AddListener(() =>
            {
                Check(stage.title.gameObject.activeInHierarchy && stage.prompt.gameObject.activeInHierarchy,
                    "Title and press-any-key prompt are visible together on the first title frame.");
                Check(stage.background.sprite == stage.shots[4] && !stage.dialogue.gameObject.activeSelf &&
                    stage.blinkFrame.Amount == 0, "The title starts lit with no dialogue or blackout.");
                SaveFrame(stage, "01-title-at-start");
                titleEvents++;
            });
            stage.Replay();
            Check(stage.CurrentPhase == IntroStage.Phase.Intro && !stage.title.gameObject.activeSelf && !stage.prompt.gameObject.activeSelf &&
                stage.dialogueFrame.gameObject.activeSelf && stage.background.sprite == stage.shots[0],
                "Startup and replay keep the office intro first.");
            SaveFrame(stage, "02-office-intro");
            int firstIntroFrame = Time.frameCount;
            await Until(() => stage.CurrentPhase == IntroStage.Phase.Title);
            Check(titleEvents == 1 && gameplayEvents == 0 && Time.frameCount > firstIntroFrame + 2,
                "The intro animates naturally into the title without starting gameplay.");
            float titleStarted = Time.time;
            stage.Advance();
            await Frames();
            Check(stage.CurrentPhase == IntroStage.Phase.Title, "Input delay prevents the title from being skipped on entry.");
            bool sawFlicker = false;
            await Until(() =>
            {
                if (!stage.title.gameObject.activeSelf) sawFlicker = true;
                if (!stage.prompt.gameObject.activeSelf) throw new Exception("Prompt disappeared during the title animation.");
                return Time.time - titleStarted > 1.1f;
            });
            Check(sawFlicker && stage.title.gameObject.activeSelf && stage.prompt.gameObject.activeSelf,
                "The existing title flicker continues after its first frame and settles with both title and prompt visible.");
            Check(gameplayEvents == 0 && stage.CurrentPhase == IntroStage.Phase.Title,
                "The title waits for input before gameplay.");
            stage.Advance();
            await Until(() => stage.CurrentPhase == IntroStage.Phase.Play);
            Check(gameplayEvents == 1, "Title input starts demo gameplay exactly once.");
            Check(stage.actor.gameObject.activeSelf && !stage.title.gameObject.activeSelf &&
                !stage.prompt.gameObject.activeSelf && stage.blinkFrame.Amount == 0,
                "Demo gameplay has a visible runner and clears the intro blackout.");

            stage.Replay();
            stage.autoplay = false;
            await Frames();
            Check(stage.CurrentPhase == IntroStage.Phase.Intro && !stage.title.gameObject.activeSelf && !stage.prompt.gameObject.activeSelf,
                "Replay returns to the office intro and hides the title and prompt.");
            for (int i = 0; i < 8 && stage.CurrentPhase == IntroStage.Phase.Intro; i++)
            {
                stage.Advance();
                await Frames();
            }
            Check(stage.CurrentPhase == IntroStage.Phase.Title && gameplayEvents == 1,
                "Manual dialogue advance finishes the intro at the title with autoplay disabled.");

            stage = await Load(GameStages.Path(GameStage.Intro));
            Check(stage.CurrentPhase == IntroStage.Phase.Intro, "The full Opening scene plays the intro first.");
            stage.SkipToTitle();
            Check(stage.title.gameObject.activeSelf && stage.prompt.gameObject.activeSelf,
                "Skipping the full intro also shows the title and prompt together immediately.");
            await Task.Delay(250);
            stage.Advance();
            await Until(() => SceneManager.GetActiveScene().name == "Day1", 15);
            await Frames();
            Check(SceneManager.sceneCount == 1 && UnityEngine.Object.FindObjectsByType<PlatformerMotor>().Length == 1 &&
                UnityEngine.Object.FindAnyObjectByType<IntroStage>() == null,
                "Full Opening loads Day1 on title input with one scene and one player.");

            File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { passed = true, checks,
                limitation = "Uses public Advance input and live player-loop frames; desktop keyboard and mouse focus are not tested." }, Formatting.Indented));
            return "PASS: " + checks.Count + " intro flow checks.";
        }
        catch (Exception error)
        {
            File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { passed = false, checks,
                error = error.ToString() }, Formatting.Indented));
            throw;
        }
    }
}
