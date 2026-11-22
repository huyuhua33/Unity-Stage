using System;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public static class VerifyMenuSceneTransitions
{
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Expected Play Mode.");
        var original = GameObject.Find("Simple Game Menu");
        original.GetComponent<SimpleGameMenu>().Open();
        Click(original, "Restart Button");
        await Until(() => !SceneFlowManager.IsLoading && original == null
            && GameObject.Find("Simple Game Menu") != null);
        if (SceneManager.GetActiveScene().path != "Assets/Scenes/Day1.unity")
            throw new InvalidOperationException("Restart loaded the wrong scene.");
        var restarted = GameObject.Find("Simple Game Menu");
        if (restarted.transform.Find("Menu Overlay").gameObject.activeSelf)
            throw new InvalidOperationException("Restart left the overlay visible.");
        foreach (var button in restarted.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) == null)
                    throw new InvalidOperationException("Missing target after reload: " + button.name);
        restarted.GetComponent<SimpleGameMenu>().Open();
        Click(restarted, "Return To Title Button");
        await Until(() => !SceneFlowManager.IsLoading
            && SceneManager.GetActiveScene().path == "Assets/Scenes/Opening.unity");
        return "PASS: Restart loaded a fresh Day1 with intact menu actions; Return to Title loaded Opening.";
    }

    static void Click(GameObject root, string name)
    {
        var button = root.GetComponentsInChildren<UnityEngine.UI.Button>(true).Single(b => b.name == name);
        ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current)
            { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
    }

    static async Task Until(Func<bool> ready)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!ready())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Scene transition did not complete.");
            await Task.Delay(50);
        }
    }
}
