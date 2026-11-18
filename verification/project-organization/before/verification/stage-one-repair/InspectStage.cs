using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using OverMyDeadBody;

public static class InspectStage
{
    public static string Feedback()
    {
        var lines = new System.Collections.Generic.List<string>();
        foreach (var obstacle in UnityEngine.Object.FindObjectsByType<StageBreakaway>().OrderBy(o => o.name))
        {
            var settings = new SerializedObject(obstacle);
            lines.Add($"{obstacle.name}: warning={settings.FindProperty("warningSeconds").floatValue}, restore={settings.FindProperty("restoreSeconds").floatValue}, crumble={settings.FindProperty("crumbleIntoPieces").boolValue}, fps={settings.FindProperty("framesPerSecond").floatValue}, continuousContact={settings.FindProperty("requireContinuousContact").boolValue}");
        }
        foreach (var lamp in UnityEngine.Object.FindObjectsByType<StageFallingLight>())
        {
            var settings = new SerializedObject(lamp);
            var glow = settings.FindProperty("backdropGlow").objectReferenceValue as SpriteRenderer;
            lines.Add($"{lamp.name}: warning={settings.FindProperty("warningSeconds").floatValue}, position={lamp.transform.position}, glow={(glow == null ? "none" : glow.name + " at " + glow.transform.position)}");
        }
        foreach (var surface in UnityEngine.Object.FindObjectsByType<PlatformSurface2D>().Where(s => s.name.Contains("Conveyor")))
            lines.Add($"{surface.name}: beltSpeed={new SerializedObject(surface).FindProperty("beltSpeed").floatValue}");
        lines.Add("Chair root scale=" + GameObject.Find("Rolling Swivel Chair").transform.localScale);
        return string.Join("\n", lines);
    }

    public static string Structure()
    {
        var scene = SceneManager.GetActiveScene();
        var colliders = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Collider2D>(true));
        var lines = colliders.Select(c => $"{c.name} | {c.GetType().Name} | {c.bounds.min}..{c.bounds.max} | trigger={c.isTrigger} | enabled={c.enabled}").ToArray();
        return string.Join("\n", lines);
    }

    public static string Run()
    {
        var scene = SceneManager.GetActiveScene();
        var sprites = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SpriteRenderer>(true));
        var lines = sprites.Select(s => $"{s.name} | {(s.sprite == null ? "MISSING" : s.sprite.name)} | {s.transform.position} | {s.bounds.size} | enabled={s.enabled}").ToArray();
        File.WriteAllLines("verification/stage-one-repair/sprite-inspection.txt", lines);
        var terrain = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/StageOne/Background/前景通道開.png").OfType<Sprite>().Select(s => s.name + " " + s.rect).ToArray();
        return scene.path + " dirty=" + scene.isDirty + "\n" + string.Join("\n", lines) + "\nTERRAIN IMPORTED:\n" + string.Join("\n", terrain);
    }
}
