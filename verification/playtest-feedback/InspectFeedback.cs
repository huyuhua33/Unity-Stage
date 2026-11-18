using System;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;

public static class InspectFeedback
{
    public static string Run()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var results = new System.Collections.Generic.List<object>();
        foreach (var s in setup) if (UnityEngine.SceneManagement.SceneManager.GetSceneByPath(s.path).isDirty) throw new Exception("Dirty scene: " + s.path);
        try
        {
            foreach (var name in new[] { "Day1", "Day2" })
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity");
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
                results.Add(Newtonsoft.Json.Linq.JToken.FromObject(new { scene = name,
                    objects = all.Where(t => t.GetComponent<WorldStageObject>() || t.GetComponent<StageBreakaway>() ||
                        t.GetComponent<Day2ElectricHazard>() || t.GetComponent<Animator>() && t.name != "Visual" ||
                        t.GetComponent<StageSecretTunnel>() || t.name.Contains("Hint") || t.name.Contains("Objective") || t.name == "Controls")
                        .Select(t => new { t.name, position = t.position.ToString(), active = t.gameObject.activeSelf,
                            components = t.GetComponents<Component>().Select(c => c.GetType().Name),
                            colliders = t.GetComponentsInChildren<Collider2D>(true).Select(c => new { c.name, pos = c.transform.position.ToString(), bounds = c.bounds.ToString(), c.isTrigger }),
                            content = t.GetComponent<WorldStageObject>()?.Content?.name,
                            breakaway = t.GetComponent<StageBreakaway>() != null ? EditorJsonUtility.ToJson(t.GetComponent<StageBreakaway>()) : null }),
                    npcClips = all.Select(t => t.GetComponent<Animator>()).Where(a => a && a.name != "Visual").Select(a => new { a.name,
                        clips = a.runtimeAnimatorController.animationClips.Select(c => new { c.name, curves = AnimationUtility.GetCurveBindings(c).Where(b=>b.propertyName.Contains("Position")).Select(b => new { b.path, b.propertyName, min = AnimationUtility.GetEditorCurve(c,b).keys.Min(k=>k.value), max = AnimationUtility.GetEditorCurve(c,b).keys.Max(k=>k.value) }) }) })
                }));
            }
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        System.IO.File.WriteAllText("verification/playtest-feedback/inspection.json", JsonConvert.SerializeObject(results, Formatting.Indented));
        return "Saved inspection.json; original scenes: " + string.Join(", ", setup.Select(s => s.path));
    }
}
