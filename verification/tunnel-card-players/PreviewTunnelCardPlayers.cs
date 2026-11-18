using System;
using System.IO;
using System.Reflection;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class PreviewTunnelCardPlayers
{
    public static string Capture()
    {
        var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/StageOne/Assemblies/Night Office.prefab");
        var previousTarget = RenderTexture.active;
        RenderTexture target = null;
        Texture2D pixels = null;
        try
        {
            // Preview the open tunnel without touching the user's current scene or player.
            foreach (var observer in root.GetComponentsInChildren<WorldStageObject>(true))
            {
                var state = new SerializedObject(observer);
                var content = state.FindProperty("content").objectReferenceValue as GameObject;
                if (content != null)
                    content.SetActive(state.FindProperty("minimumGrade").intValue <= 1 && state.FindProperty("maximumGrade").intValue >= 1);
            }
            var encounter = root.GetComponentInChildren<TunnelCardPlayers>(true);
            var visual = encounter.GetComponentInChildren<SpriteRenderer>(true);
            visual.enabled = true;
            Color savedTint = visual.color;
            if (Mathf.Abs(savedTint.r - 0.72f) > 0.001f || Mathf.Abs(savedTint.g - 0.73f) > 0.001f || Mathf.Abs(savedTint.b - 0.78f) > 0.001f)
                throw new Exception("The assembly does not inherit the saved darker tint.");

            var cameraObject = new GameObject("Tunnel tint preview", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, root.scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = root.scene;
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 2f;
            camera.transform.position = new Vector3(52.5f, 5.35f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.067f, 0.13f, 1f);
            target = new RenderTexture(1200, 600, 24);
            camera.targetTexture = target;
            pixels = new Texture2D(1200, 600, TextureFormat.RGBA32, false);
            string directory = "verification/tunnel-card-players";
            foreach (string state in new[] { "playing", "escape" })
            {
                var property = typeof(TunnelCardPlayers).GetField(state == "playing" ? "playingFrames" : "escapeFrames", BindingFlags.Instance | BindingFlags.NonPublic);
                var frames = (Sprite[])property.GetValue(encounter);
                visual.sprite = frames[state == "playing" ? 0 : 3];
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0f, 0f, 1200f, 600f), 0, 0);
                pixels.Apply();
                File.WriteAllBytes($"{directory}/darker-{state}.png", pixels.EncodeToPNG());
            }
            return "Verified the placed encounter inherits RGBA(0.72, 0.73, 0.78, 1), and rendered playing and escape previews in a separate scene.";
        }
        finally
        {
            RenderTexture.active = previousTarget;
            if (pixels != null) Object.DestroyImmediate(pixels);
            if (target != null) Object.DestroyImmediate(target);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
