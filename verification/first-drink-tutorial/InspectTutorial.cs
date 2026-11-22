using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InspectTutorial
{
    public static string Run()
    {
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/Day2.unity");
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene("Assets/Scenes/Day2.unity", OpenSceneMode.Additive);
        try
        {
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            return JsonConvert.SerializeObject(new {
                bottles = all.Select(t => t.GetComponent<Day3Bottle>()).Where(b => b != null).OrderBy(b => b.transform.position.x).Take(2).Select(b => new { b.name, position = b.transform.position.ToString() }),
                surfaces = all.Select(t => t.GetComponent<Collider2D>()).Where(c => c != null && !c.isTrigger && c.bounds.min.x < 20 && c.bounds.max.x > 0).Select(c => new { path = Path(c.transform), position = c.transform.position.ToString(), min = c.bounds.min.ToString(), max = c.bounds.max.ToString(), active = c.gameObject.activeInHierarchy, type = c.GetType().Name }),
                actor = all.Where(t => t.GetComponent<PlatformerMotor>() != null).Select(t => new { position = t.position.ToString(), gravity = t.GetComponent<Rigidbody2D>().gravityScale })
            });
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
    private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
