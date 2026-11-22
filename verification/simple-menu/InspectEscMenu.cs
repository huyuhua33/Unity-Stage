using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InspectEscMenu
{
    public static string Run()
    {
        var scene = SceneManager.GetActiveScene();
        var root = scene.GetRootGameObjects().Single(g => g.name == "Simple Game Menu");
        return Newtonsoft.Json.JsonConvert.SerializeObject(new
        {
            scene = scene.path,
            dirty = scene.isDirty,
            play = Application.isPlaying,
            menu = root.GetComponentsInChildren<UnityEngine.UI.Button>(true).Select(b => new
            {
                b.name,
                active = b.gameObject.activeSelf,
                calls = Enumerable.Range(0, b.onClick.GetPersistentEventCount())
                    .Select(i => b.onClick.GetPersistentTarget(i)?.name + "." + b.onClick.GetPersistentMethodName(i)).ToArray()
            }).ToArray(),
            cards = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RectTransform>(true))
                .Where(t => t.name == "Controls Card").Select(t => new
                {
                    path = t.parent.name + "/" + t.name,
                    active = t.gameObject.activeSelf,
                    position = t.anchoredPosition.ToString(),
                    size = t.sizeDelta.ToString(),
                    prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t),
                    text = t.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(x => new
                        { x.name, x.text, x.enabled, active = x.gameObject.activeSelf }).ToArray()
                }).ToArray()
        });
    }
}
