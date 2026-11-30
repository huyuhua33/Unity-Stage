using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyAlertBrightness
{
    private const string Folder = "verification/menu-alert-brightness/";
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static T[] Find<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects()
        .SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
    private static async Task Wait(float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until) await Task.Delay(10);
    }
    public static string Snapshot()
    {
        Require(!Application.isPlaying, "Snapshot outside Play Mode.");
        string json = JsonConvert.SerializeObject(new
        {
            brightnessExists = PlayerPrefs.HasKey(GameBrightness.PreferenceKey),
            brightness = PlayerPrefs.GetFloat(GameBrightness.PreferenceKey, 1f),
            alertExists = PlayerPrefs.HasKey(GameBrightness.AlertPreferenceKey),
            alert = PlayerPrefs.GetFloat(GameBrightness.AlertPreferenceKey, 1f),
            scene = SceneManager.GetActiveScene().path
        }, Formatting.Indented);
        File.WriteAllText(Folder + "preference-before.json", json);
        return json;
    }
    private static MeshRenderer[] VisibleOutlines() => Find<HazardOutline>()
        .SelectMany(e => e.GetComponentsInChildren<MeshRenderer>(true))
        .Where(r => r.name == "Hazard Outline" && r.gameObject.activeInHierarchy && r.enabled).ToArray();
    private static Color32[] Capture(string name)
    {
        var camera = Camera.main;
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var oldRect = camera.rect;
        var oldPosition = camera.transform.position;
        float oldAspect = camera.aspect, oldSize = camera.orthographicSize;
        var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target; camera.rect = new Rect(0, 0, 1, 1); camera.aspect = 1280f / 720f;
            var frame = camera.GetComponent<RoomCameraController>().CurrentRoomBounds;
            camera.orthographicSize = Mathf.Max(frame.height * .5f, frame.width / (2f * camera.aspect));
            // D2's first powered hazard is outside the starting camera room.
            // Frame the same active outline in both samples to test the actual shader.
            if (SceneManager.GetActiveScene().name == "Day2")
            {
                var bounds = VisibleOutlines().First().bounds;
                camera.transform.position = new Vector3(bounds.center.x, bounds.center.y, oldPosition.z);
                camera.orthographicSize = Mathf.Max(3f, bounds.size.y, bounds.size.x / camera.aspect);
            }
            camera.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
            File.WriteAllBytes(Folder + name + ".png", image.EncodeToPNG());
            return image.GetPixels32();
        }
        finally
        {
            camera.targetTexture = oldTarget; camera.rect = oldRect; camera.aspect = oldAspect; camera.orthographicSize = oldSize;
            camera.transform.position = oldPosition;
            RenderTexture.active = oldActive; Object.Destroy(image); RenderTexture.ReleaseTemporary(target);
        }
    }
    private static double Luminance(Color32 p) => (.2126 * p.r + .7152 * p.g + .0722 * p.b) / 255.0;
    private static bool Visible(HazardOutline h) => h.GetComponentsInChildren<MeshRenderer>(true)
        .Any(r => r.name == "Hazard Outline" && r.gameObject.activeInHierarchy);

    public static async Task<string> Run()
    {
        Require(Application.isPlaying && SceneManager.GetActiveScene().name == "Day1", "Start Day1 Play Mode.");
        var before = JObject.Parse(File.ReadAllText(Folder + "preference-before.json"));
        float originalBrightness = (float)before["brightness"];
        var reports = new List<object>();
        var errors = new List<string>();
        Application.LogCallback capture = (message, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += capture;
        int startFrame = Time.frameCount;
        try
        {
            foreach (string scene in new[] { "Day1", "Day2", "Day3" })
            {
                if (SceneManager.GetActiveScene().name != scene)
                {
                    var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + scene + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                    while (!load.isDone) await Task.Delay(10);
                }
                await Wait(.2f);
                foreach (var narrative in Find<NarrativePlayer>()) narrative.enabled = false;
                var actor = Find<CharacterAbilityController>().Single();
                actor.Body.constraints = RigidbodyConstraints2D.FreezeAll;
                actor.Body.gravityScale = 0f; actor.Body.linearVelocity = Vector2.zero;
                int colliderCount = Find<Collider2D>().Length;
                var menu = Find<SimpleGameMenu>().Single();
                var settings = menu.GetComponent<GameBrightness>();
                var slider = menu.transform.Find("Menu Overlay/Main Panel/Content/Alert Brightness/Slider").GetComponent<UnityEngine.UI.Slider>();
                var label = slider.transform.parent.Find("Value").GetComponent<TMP_Text>();
                Require(Mathf.Approximately(settings.Value, originalBrightness), scene + ": world brightness changed.");
                Require(Mathf.Approximately(GameBrightness.AlertBrightness, scene == "Day1" ? (float)before["alert"] : 1.5f), scene + ": alert preference did not load.");
                float deadline = Time.realtimeSinceStartup + 3f;
                while (VisibleOutlines().Length == 0 && Time.realtimeSinceStartup < deadline) await Wait(.02f);
                Require(VisibleOutlines().Length > 0, scene + ": no visible danger to test.");
                menu.Open(); await Wait(.04f);
                Require(Time.timeScale == 0f, "Menu did not pause.");
                slider.value = -1f; await Wait(.04f);
                Require(GameBrightness.AlertBrightness == .5f && label.text == "50%", "Alert slider minimum not wired.");
                var dark = Capture(scene + "-50");
                slider.value = 1f; await Wait(.04f);
                Require(GameBrightness.AlertBrightness == 2f && label.text == "200%", "Alert slider maximum not wired.");
                var bright = Capture(scene + "-200");
                var changed = Enumerable.Range(0, dark.Length).Where(i =>
                    Math.Abs(dark[i].r - bright[i].r) + Math.Abs(dark[i].g - bright[i].g) + Math.Abs(dark[i].b - bright[i].b) > 6).ToArray();
                Require(changed.Length > 30 && changed.Length < dark.Length * .05, scene + ": alert slider did not selectively affect outlines: " + changed.Length);
                double low = changed.Average(i => Luminance(dark[i]));
                double high = changed.Average(i => Luminance(bright[i]));
                Require(high > low * 1.15, scene + ": rendered alert brightness did not increase.");
                Require(Mathf.Approximately(settings.Value, originalBrightness), "Alert slider moved world brightness.");
                foreach (var renderer in VisibleOutlines())
                {
                    var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                    Require(block.GetFloat("_Brightness") == 2f, "Outline did not receive live alert brightness.");
                }

                if (scene == "Day1")
                {
                    var area = (RectTransform)slider.handleRect.parent;
                    Vector3 point = area.TransformPoint(new Vector3(Mathf.Lerp(area.rect.xMin, area.rect.xMax, .65f), area.rect.center.y));
                    var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = RectTransformUtility.WorldToScreenPoint(null, point) };
                    slider.OnPointerDown(pointer); slider.OnDrag(pointer); slider.OnPointerUp(pointer);
                    float dragged = GameBrightness.AlertBrightness;
                    Require(dragged > 1.1f && dragged < 1.4f, "Mouse drag failed while paused.");
                    slider.OnMove(new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Right, moveVector = Vector2.right });
                    Require(GameBrightness.AlertBrightness > dragged, "Keyboard adjustment failed while paused.");
                    float alert = GameBrightness.AlertBrightness;
                    settings.SetBrightness(2f);
                    Require(GameBrightness.AlertBrightness == alert, "World slider moved alert preference.");
                    settings.SetBrightness(originalBrightness);
                    settings.SetAlertBrightness(1.5f);
                    Canvas.ForceUpdateCanvases();
                    var panel = (RectTransform)menu.transform.Find("Menu Overlay/Main Panel");
                    var corners = new Vector3[4]; panel.GetWorldCorners(corners);
                    Require(corners.All(c => c.x >= 0 && c.y >= 0 && c.x <= Screen.width && c.y <= Screen.height), "Menu card outside screen.");
                    ((RectTransform)slider.transform.parent).GetWorldCorners(corners);
                    Require(corners.All(c => panel.rect.Contains(panel.InverseTransformPoint(c))), "Alert row outside card.");
                    ScreenCapture.CaptureScreenshot(Path.GetFullPath(Folder + "menu.png"));
                    await Wait(.15f);
                }
                settings.SetAlertBrightness(1.5f); menu.Close();
                Require(PlayerPrefs.GetFloat(GameBrightness.AlertPreferenceKey) == 1.5f && Time.timeScale == 1f, "Preference save / resume failed.");

                bool blinkVerified = false;
                var effects = Find<HazardOutline>();
                if (scene == "Day2") Require(effects.All(e => !new SerializedObject(e).FindProperty("pulse").boolValue), "D2 unexpectedly blinks.");
                else
                {
                    var glasses = effects.Where(e => e.isActiveAndEnabled && e.GetComponent<Collider2D>() != null && e.GetComponent<Collider2D>().enabled
                        && new SerializedObject(e).FindProperty("pulse").boolValue && e.GetComponentsInChildren<SpriteRenderer>(true).Any(s => s.enabled && s.sprite != null))
                        .Where(e => scene != "Day3" || e.GetComponent<Day3Danger>() != null && e.GetComponent<Day3Faller>() == null).ToArray();
                    Require(glasses.Length >= 2, "Insufficient blinking dangers.");
                    bool sawOn = false, sawOff = false;
                    deadline = Time.realtimeSinceStartup + 1.4f;
                    while (Time.realtimeSinceStartup < deadline)
                    {
                        await Wait(.04f);
                        bool visible = Visible(glasses[0]);
                        Require(glasses.All(g => Visible(g) == visible), "Danger blink lost synchronization.");
                        sawOn |= visible; sawOff |= !visible;
                    }
                    Require(sawOn && sawOff, "Danger stopped blinking.");
                    blinkVerified = true;
                }
                Require(Find<Collider2D>().Length == colliderCount, "Alert brightness changed collision count.");
                reports.Add(new { scene, changedPixels = changed.Length, low, high, persisted = true, blinkVerified, passed = true });
            }
            Require(errors.Count == 0, string.Join("\n", errors));
            string json = JsonConvert.SerializeObject(new { passed = true, startFrame, endFrame = Time.frameCount, reports, errors }, Formatting.Indented);
            File.WriteAllText(Folder + "play-verification.json", json); return json;
        }
        catch (Exception error)
        {
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, error = error.ToString(), reports, errors }, Formatting.Indented)); throw;
        }
        finally
        {
            Application.logMessageReceived -= capture;
            foreach (var menu in Find<SimpleGameMenu>()) menu.Close();
            foreach (var settings in Find<GameBrightness>())
            {
                settings.SetBrightness(originalBrightness); settings.SetAlertBrightness((float)before["alert"]); settings.Save();
            }
            if ((bool)before["brightnessExists"]) PlayerPrefs.SetFloat(GameBrightness.PreferenceKey, originalBrightness);
            else PlayerPrefs.DeleteKey(GameBrightness.PreferenceKey);
            if ((bool)before["alertExists"]) PlayerPrefs.SetFloat(GameBrightness.AlertPreferenceKey, (float)before["alert"]);
            else PlayerPrefs.DeleteKey(GameBrightness.AlertPreferenceKey);
            PlayerPrefs.Save();
        }
    }
}
