using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyMenuBrightness
{
    private const string Folder = "verification/menu-brightness/";
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static T[] Find<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
    private static async Task Wait(float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until) await Task.Delay(10);
    }
    public static string SnapshotPreference()
    {
        string json = JsonConvert.SerializeObject(new { exists = PlayerPrefs.HasKey(GameBrightness.PreferenceKey), value = PlayerPrefs.GetFloat(GameBrightness.PreferenceKey, GameBrightness.Default) });
        File.WriteAllText(Folder + "preference-before.json", json);
        return json;
    }
    private static double CaptureWorld(string name)
    {
        var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var oldRect = camera.rect;
        float oldAspect = camera.aspect, oldSize = camera.orthographicSize;
        var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target; camera.rect = new Rect(0f, 0f, 1f, 1f); camera.aspect = 1280f / 720f;
            var frame = camera.GetComponent<RoomCameraController>().CurrentRoomBounds;
            camera.orthographicSize = Mathf.Max(frame.height * 0.5f, frame.width / (2f * camera.aspect));
            camera.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
            File.WriteAllBytes(Folder + name + ".png", image.EncodeToPNG());
            return image.GetPixels32().Average(p => (0.2126 * p.r + 0.7152 * p.g + 0.0722 * p.b) / 255.0);
        }
        finally
        {
            camera.targetTexture = oldTarget; camera.rect = oldRect; camera.aspect = oldAspect; camera.orthographicSize = oldSize;
            RenderTexture.active = oldActive; Object.Destroy(image); RenderTexture.ReleaseTemporary(target);
        }
    }
    private static void FreezeActor()
    {
        foreach (var player in Find<NarrativePlayer>()) player.enabled = false;
        var actor = Find<CharacterAbilityController>().Single();
        actor.Body.constraints = RigidbodyConstraints2D.FreezeAll;
        actor.Body.gravityScale = 0f; actor.Body.linearVelocity = Vector2.zero;
    }
    public static async Task<string> Run()
    {
        Require(Application.isPlaying && SceneManager.GetActiveScene().name == "Day1", "Start D1 Play Mode.");
        var before = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Folder + "preference-before.json"));
        var reports = new List<object>();
        var errors = new List<string>();
        Application.LogCallback capture = (message, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += capture;
        int startFrame = Time.frameCount;
        try
        {
            await Wait(0.3f); FreezeActor();
            var menu = Find<SimpleGameMenu>().Single();
            var brightness = menu.GetComponent<GameBrightness>();
            Require(brightness != null && Mathf.Abs(brightness.Value - (float)before["value"]) < 0.001f, "Saved brightness did not load.");
            var slider = menu.GetComponentInChildren<UnityEngine.UI.Slider>(true);
            var label = slider.transform.parent.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Value");
            var input = Find<UnityEngine.InputSystem.PlayerInput>().Single();
            bool inputBefore = input.inputIsActive;
            menu.Open(); await Wait(0.1f); Canvas.ForceUpdateCanvases();
            Require(Time.timeScale == 0f && !input.inputIsActive, "Menu did not pause and gate gameplay input.");
            slider.value = -1f;
            Require(brightness.Value == 0.5f && label.text == "50%", "Slider minimum not connected.");
            double dark = CaptureWorld("day1-50");
            slider.value = 0f;
            Require(brightness.Value == 1f && label.text == "100%", "Slider neutral not connected.");
            Require(!Camera.main.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing, "Neutral brightness changed authored camera settings.");
            double normal = CaptureWorld("day1-100");
            slider.value = 1f;
            Require(brightness.Value == 2f && label.text == "200%", "Slider maximum not connected.");
            double light = CaptureWorld("day1-200");
            Require(dark < normal * 0.9 && light > normal * 1.1, "Slider does not visibly change rendered brightness: " + dark + ", " + normal + ", " + light);
            brightness.SetBrightness(100f); Require(brightness.Value == 2f, "Maximum not clamped.");
            brightness.SetBrightness(-100f); Require(brightness.Value == 0.5f, "Minimum not clamped.");

            // Exercise Slider's actual pointer and keyboard handlers while the game is paused.
            var area = (RectTransform)slider.handleRect.parent;
            Vector3 point = area.TransformPoint(new Vector3(Mathf.Lerp(area.rect.xMin, area.rect.xMax, 0.65f), area.rect.center.y));
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = RectTransformUtility.WorldToScreenPoint(null, point) };
            slider.OnPointerDown(pointer); slider.OnDrag(pointer); slider.OnPointerUp(pointer);
            float dragged = brightness.Value;
            Require(dragged > 1.1f && dragged < 1.4f, "Pointer drag did not move brightness.");
            slider.OnMove(new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Right, moveVector = Vector2.right });
            Require(brightness.Value > dragged, "Keyboard brightness adjustment failed.");
            brightness.SetBrightness(1.5f);
            Canvas.ForceUpdateCanvases();
            var main = (GameObject)new SerializedObject(menu).FindProperty("mainPanel").objectReferenceValue;
            var corners = new Vector3[4]; main.GetComponent<RectTransform>().GetWorldCorners(corners);
            Require(corners.All(c => c.x >= 0f && c.y >= 0f && c.x <= Screen.width && c.y <= Screen.height), "Menu card is outside the screen.");
            var row = (RectTransform)slider.transform.parent;
            row.GetWorldCorners(corners);
            var panel = main.GetComponent<RectTransform>();
            Require(corners.All(c => panel.rect.Contains(panel.InverseTransformPoint(c))), "Brightness row is outside the menu card.");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Folder + "menu.png"));
            await Wait(0.2f);
            menu.Close();
            Require(Time.timeScale == 1f && input.inputIsActive == inputBefore, "Menu failed to restore time/input.");
            Require(PlayerPrefs.GetFloat(GameBrightness.PreferenceKey) == 1.5f, "Brightness not saved on close.");
            reports.Add(new { scene = "Day1", dark, normal, light, pointer = true, keyboard = true, pauseAndResume = true, passed = true });

            foreach (string scene in new[] { "Day2", "Day3" })
            {
                var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + scene + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                while (!load.isDone) await Task.Delay(10);
                await Wait(0.2f); FreezeActor();
                menu = Find<SimpleGameMenu>().Single(); brightness = menu.GetComponent<GameBrightness>();
                Require(Mathf.Abs(brightness.Value - 1.5f) < 0.001f, scene + ": brightness did not persist.");
                menu.Open();
                double bright = CaptureWorld(scene + "-150");
                brightness.SetBrightness(1f);
                double baseline = CaptureWorld(scene + "-100");
                Require(bright > baseline * 1.05, scene + ": brightness not rendered after scene load.");
                brightness.SetBrightness(1.5f); menu.Close();
                reports.Add(new { scene, persisted = true, baseline, bright, passed = true });
            }
            Require(errors.Count == 0, string.Join("\n", errors));
            string result = JsonConvert.SerializeObject(new { passed = true, startFrame, endFrame = Time.frameCount, reports, errors }, Formatting.Indented);
            File.WriteAllText(Folder + "play-verification.json", result); return result;
        }
        catch (Exception error)
        {
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, error = error.ToString(), reports, errors }, Formatting.Indented)); throw;
        }
        finally
        {
            Application.logMessageReceived -= capture;
            foreach (var menu in Find<SimpleGameMenu>()) menu.Close();
            foreach (var brightness in Find<GameBrightness>()) brightness.SetBrightness((float)before["value"]);
            if ((bool)before["exists"]) PlayerPrefs.SetFloat(GameBrightness.PreferenceKey, (float)before["value"]);
            else PlayerPrefs.DeleteKey(GameBrightness.PreferenceKey);
            PlayerPrefs.Save();
        }
    }
}
