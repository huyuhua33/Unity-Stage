using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

// Editor-only construction helper, run with Unity Pipeline script run.
// The menu uses serialized UnityEvents and the project's existing scene flow.
public static class BuildSimpleMenu
{
    const string PrefabPath = "Assets/Prefabs/Presentation/Simple Game Menu.prefab";
    static readonly Color Ink = new Color32(20, 24, 38, 255);
    static readonly Color Paper = new Color32(247, 237, 214, 255);
    static readonly Color Gold = new Color32(225, 179, 93, 255);
    static TMP_FontAsset font;

    public static string Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build the menu in Edit Mode.");
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Day1.unity")
            throw new InvalidOperationException("Expected the inspected Day1 scene.");
        if (scene.GetRootGameObjects().Any(g => g.name == "Simple Game Menu"))
            throw new InvalidOperationException("The menu already exists; edit it in place.");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (font == null) throw new InvalidOperationException("The existing TMP font is missing.");

        Directory.CreateDirectory("verification/simple-menu/before");
        string backup = "verification/simple-menu/before/Day1.unity";
        if (!File.Exists(backup)) File.Copy(scene.path, backup);
        Directory.CreateDirectory("Assets/Prefabs/Presentation");

        GameObject root = Node("Simple Game Menu", null, typeof(Canvas),
            typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(root, scene);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;

        var open = Button("Menu Button", root.transform, "MENU", false);
        var openRect = (RectTransform)open.transform;
        openRect.anchorMin = openRect.anchorMax = openRect.pivot = new Vector2(0, 1);
        openRect.sizeDelta = new Vector2(170, 58);
        openRect.anchoredPosition = new Vector2(32, -32);
        open.GetComponentInChildren<TMP_Text>().fontSize = 22;

        GameObject overlay = Node("Menu Overlay", root.transform, typeof(UnityEngine.UI.Image));
        Stretch((RectTransform)overlay.transform);
        overlay.GetComponent<UnityEngine.UI.Image>().color = new Color(.025f, .035f, .07f, .8f);
        overlay.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
        GameObject main = Card("Main Panel", overlay.transform, new Vector2(600, 720));
        var content = Node("Content", main.transform, typeof(UnityEngine.UI.VerticalLayoutGroup));
        Stretch((RectTransform)content.transform, new Vector2(44, 34), new Vector2(-44, -38));
        Layout(content, 14);

        Text("Chapter", content.transform, "DAY 01  /  NIGHT OFFICE", 18, Gold, 30);
        var title = Text("Title", content.transform, "OVER MY\nDEAD BODY", 48, Paper, 124);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 3;
        Text("Subtitle", content.transform, "A long night. A little way home.", 21,
            new Color32(184, 190, 203, 255), 36);
        Divider(content.transform);
        var resume = Button("Continue Button", content.transform, "CONTINUE", true);
        var restart = Button("Restart Button", content.transform, "RESTART LEVEL", false);
        var controls = Button("Controls Button", content.transform, "CONTROLS", false);
        var toTitle = Button("Return To Title Button", content.transform, "RETURN TO TITLE", false);
        Text("Navigation Hint", content.transform, "ARROWS TO SELECT  /  ENTER TO CONFIRM", 14,
            new Color32(151, 159, 179, 255), 28);

        GameObject help = Card("Controls Panel", overlay.transform, new Vector2(600, 720));
        var helpContent = Node("Content", help.transform, typeof(UnityEngine.UI.VerticalLayoutGroup));
        Stretch((RectTransform)helpContent.transform, new Vector2(44, 34), new Vector2(-44, -38));
        Layout(helpContent, 14);
        Text("Eyebrow", helpContent.transform, "THE BASICS", 18, Gold, 30);
        var helpTitle = Text("Title", helpContent.transform, "CONTROLS", 43, Paper, 72);
        helpTitle.fontStyle = FontStyles.Bold;
        Divider(helpContent.transform);
        ControlRow(helpContent.transform, "Move", "A / D  or  ARROWS");
        ControlRow(helpContent.transform, "Jump", "SPACE / W / UP");
        ControlRow(helpContent.transform, "Increase drunkenness", "E");
        ControlRow(helpContent.transform, "Decrease drunkenness", "K");
        ControlRow(helpContent.transform, "Use skill", "J");
        ControlRow(helpContent.transform, "Restart level", "R");
        var back = Button("Back Button", helpContent.transform, "BACK", true);
        help.SetActive(false);

        var restartFlow = Flow("Restart Scene", root.transform, scene.path);
        var titleFlow = Flow("Title Scene", root.transform, "Assets/Scenes/Opening.unity");
        UnityEventTools.AddBoolPersistentListener(open.onClick, main.SetActive, true);
        UnityEventTools.AddBoolPersistentListener(open.onClick, help.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(open.onClick, overlay.SetActive, true);
        UnityEventTools.AddBoolPersistentListener(resume.onClick, overlay.SetActive, false);
        UnityEventTools.AddPersistentListener(restart.onClick, restartFlow.LoadGameplay);
        UnityEventTools.AddPersistentListener(toTitle.onClick, titleFlow.LoadGameplay);
        UnityEventTools.AddBoolPersistentListener(controls.onClick, help.SetActive, true);
        UnityEventTools.AddBoolPersistentListener(controls.onClick, main.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(back.onClick, main.SetActive, true);
        UnityEventTools.AddBoolPersistentListener(back.onClick, help.SetActive, false);
        Navigate(new[] { resume, restart, controls, toTitle });
        Navigate(new[] { back });
        overlay.SetActive(false);

        GameObject asset = PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
        if (asset == null) throw new InvalidOperationException("Menu prefab was not saved.");

        var systems = scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<EventSystem>(true)).ToArray();
        if (systems.Length > 1) throw new InvalidOperationException("Multiple EventSystems found.");
        var events = systems.SingleOrDefault();
        if (events == null)
        {
            var go = new GameObject("UI Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            SceneManager.MoveGameObjectToScene(go, scene);
            events = go.GetComponent<EventSystem>();
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            Undo.RegisterCreatedObjectUndo(go, "Add menu event system");
        }
        events.firstSelectedGameObject = open.gameObject;
        events.GetComponent<InputSystemUIInputModule>().deselectOnBackgroundClick = false;
        Select(open, events, resume);
        Select(resume, events, open);
        Select(controls, events, back);
        Select(back, events, controls);
        var player = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerInput>(true)).Single();
        UnityEventTools.AddPersistentListener(open.onClick, player.DeactivateInput);
        UnityEventTools.AddPersistentListener(resume.onClick, player.ActivateInput);

        PrefabUtility.RecordPrefabInstancePropertyModifications(events);
        Undo.RegisterCreatedObjectUndo(root, "Add simple game menu");
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Day1.");
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        return "Saved Day1 with a simple menu, reusable prefab, four connected actions and one Input System EventSystem.";
    }

    static GameObject Node(string name, Transform parent, params Type[] types)
    {
        var go = new GameObject(name, new[] { typeof(RectTransform) }.Concat(types).ToArray());
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    static void Stretch(RectTransform rect, Vector2? min = null, Vector2? max = null)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min ?? Vector2.zero;
        rect.offsetMax = max ?? Vector2.zero;
    }

    static GameObject Card(string name, Transform parent, Vector2 size)
    {
        var go = Node(name, parent, typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Outline));
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        go.GetComponent<UnityEngine.UI.Image>().color = Ink;
        go.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
        go.GetComponent<UnityEngine.UI.Outline>().effectColor = new Color(Gold.r, Gold.g, Gold.b, .6f);
        go.GetComponent<UnityEngine.UI.Outline>().effectDistance = new Vector2(2, -2);
        return go;
    }

    static void Layout(GameObject go, float spacing)
    {
        var group = go.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        group.spacing = spacing;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = true;
        group.childForceExpandHeight = false;
        group.childAlignment = TextAnchor.UpperCenter;
    }

    static void Height(GameObject go, float height)
    {
        var element = go.AddComponent<UnityEngine.UI.LayoutElement>();
        element.minHeight = element.preferredHeight = height;
        element.flexibleHeight = 0;
    }

    static TMP_Text Text(string name, Transform parent, string value, int size, Color color, float height)
    {
        var go = Node(name, parent, typeof(TextMeshProUGUI));
        var text = go.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        Height(go, height);
        return text;
    }

    static UnityEngine.UI.Button Button(string name, Transform parent, string label, bool primary)
    {
        var go = Node(name, parent, typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        Height(go, 62);
        var image = go.GetComponent<UnityEngine.UI.Image>();
        image.color = Color.white;
        image.raycastTarget = true;
        var button = go.GetComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = primary ? Paper : new Color32(39, 46, 65, 255);
        colors.highlightedColor = primary ? Gold : new Color32(76, 85, 108, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = primary ? new Color32(194, 149, 70, 255) : new Color32(96, 105, 127, 255);
        colors.fadeDuration = .12f;
        button.colors = colors;
        var text = Text("Label", go.transform, label, 23, primary ? Ink : Paper, 62);
        text.fontStyle = FontStyles.Bold;
        text.characterSpacing = 1.5f;
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform, new Vector2(16, 0), new Vector2(-16, 0));
        return button;
    }

    static void Divider(Transform parent)
    {
        var line = Node("Divider", parent, typeof(UnityEngine.UI.Image));
        line.GetComponent<UnityEngine.UI.Image>().color = new Color(Gold.r, Gold.g, Gold.b, .4f);
        line.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
        Height(line, 2);
    }

    static void ControlRow(Transform parent, string label, string key)
    {
        var row = Node(label, parent, typeof(UnityEngine.UI.HorizontalLayoutGroup));
        Height(row, 48);
        var layout = row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
        var name = Text("Action", row.transform, label, 20, Paper, 48);
        name.GetComponent<UnityEngine.UI.LayoutElement>().preferredWidth = 265;
        var binding = Text("Keys", row.transform, key, 19, Gold, 48);
        binding.GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1;
        binding.alignment = TextAlignmentOptions.MidlineRight;
    }

    static OverMyDeadBody.SceneFlowManager Flow(string name, Transform parent, string path)
    {
        var flow = Node(name, parent, typeof(OverMyDeadBody.SceneFlowManager))
            .GetComponent<OverMyDeadBody.SceneFlowManager>();
        var settings = new SerializedObject(flow);
        settings.FindProperty("gameplayScene").stringValue = path;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return flow;
    }

    static void Select(UnityEngine.UI.Button source, EventSystem events, UnityEngine.UI.Button target)
    {
        UnityEventTools.AddObjectPersistentListener<GameObject>(source.onClick, events.SetSelectedGameObject, target.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(source);
    }

    static void Navigate(UnityEngine.UI.Button[] buttons)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            var navigation = buttons[i].navigation;
            navigation.mode = UnityEngine.UI.Navigation.Mode.Explicit;
            navigation.selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length];
            navigation.selectOnDown = buttons[(i + 1) % buttons.Length];
            buttons[i].navigation = navigation;
        }
    }
}
