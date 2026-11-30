using System;
using System.Linq;
using OverMyDeadBody;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class InstallAlertBrightness
{
    public static string Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Install outside Play Mode.");
        const string path = "Assets/Prefabs/Presentation/Simple Game Menu.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var menu = root.GetComponent<SimpleGameMenu>();
            var data = new SerializedObject(menu);
            var main = (GameObject)data.FindProperty("mainPanel").objectReferenceValue;
            var original = main.transform.Find("Content/Brightness");
            if (original == null) throw new Exception("Existing brightness row missing.");
            var content = original.parent;
            var row = content.Find("Alert Brightness");
            if (row == null)
            {
                row = UnityEngine.Object.Instantiate(original.gameObject, content, false).transform;
                row.name = "Alert Brightness";
            }
            row.SetSiblingIndex(original.GetSiblingIndex() + 1);
            row.Find("Label").GetComponent<TMP_Text>().text = "ALERT BRIGHTNESS";
            var label = row.Find("Value").GetComponent<TMP_Text>();
            label.text = "100%";
            var slider = row.GetComponentInChildren<UnityEngine.UI.Slider>(true);
            slider.SetValueWithoutNotify(0f);
            var settings = new SerializedObject(root.GetComponent<GameBrightness>());
            settings.FindProperty("alertSlider").objectReferenceValue = slider;
            settings.FindProperty("alertValueLabel").objectReferenceValue = label;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var card = main.GetComponent<RectTransform>();
            card.sizeDelta = new Vector2(card.sizeDelta.x, 1012f);
            var selectables = Enumerable.Range(0, content.childCount).Select(i => content.GetChild(i))
                .Select(t => t.GetComponent<UnityEngine.UI.Selectable>() ?? t.GetComponentInChildren<UnityEngine.UI.Selectable>(true))
                .Where(s => s != null).ToArray();
            for (int i = 0; i < selectables.Length; i++)
            {
                var nav = selectables[i].navigation;
                nav.mode = UnityEngine.UI.Navigation.Mode.Explicit;
                nav.selectOnUp = selectables[(i + selectables.Length - 1) % selectables.Length];
                nav.selectOnDown = selectables[(i + 1) % selectables.Length];
                nav.selectOnLeft = nav.selectOnRight = null;
                selectables[i].navigation = nav;
            }
            if (slider.fillRect == null || slider.handleRect == null || selectables.Length != 7)
                throw new Exception("Alert brightness UI incomplete.");
            PrefabUtility.SaveAsPrefabAsset(root, path);
            return "Added independent ALERT BRIGHTNESS below BRIGHTNESS; seven menu controls connected.";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
