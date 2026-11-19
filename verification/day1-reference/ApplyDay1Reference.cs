using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ApplyDay1Reference
{
    private const string Folder = "verification/day1-reference/";
    private const string Art = "Assets/Art/StageOne/Objects/";
    private static Transform root;

    public static string Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != "Assets/Scenes/Day1.unity" || scene.isDirty)
            throw new InvalidOperationException("Apply in the saved Day1 edit scene.");
        Directory.CreateDirectory(Folder + "before");
        string backup = Folder + "before/Day1.unity";
        if (!File.Exists(backup)) File.Copy(scene.path, backup);
        root = scene.GetRootGameObjects().Single(g => g.name == "01 - Night Office").transform;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Align Day1 to imported level artwork");
        try
        {
            // The final illustration has a continuous floor at pixel 680. The old
            // blockout's raised islands and pedestal no longer belong to that drawing.
            foreach (string name in new[] { "Office Entry", "Office Floor 02", "Office Floor 03", "Raised Pedestal", "Office Landing", "Between Walkways", "Stairwell Approach" })
            {
                var go = Find(name).gameObject;
                Undo.RecordObject(go, "Retire blockout terrain");
                go.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            }
            var floorObject = Find("Foundation Trim").gameObject;
            var floor = floorObject.GetComponent<BoxCollider2D>();
            if (floor == null) floor = Undo.AddComponent<BoxCollider2D>(floorObject);
            Undo.RecordObject(floor, "Match illustrated ground");
            floor.size = new Vector2(80f, 0.625f);
            floor.offset = Vector2.zero;
            floor.isTrigger = false;
            Record(floor);

            var serviceFoot = Find("Service Landing").GetComponents<BoxCollider2D>().Single(b => b.offset.x > 1f);
            Undo.RecordObject(serviceFoot, "Remove support above visible ground");
            serviceFoot.enabled = false;
            Record(serviceFoot);

            // Keep the contact reveal and NPC encounter. The reference shows the
            // corridor artwork, so its old opaque cover is no longer rendered.
            var cover = Find("Duct Cover (Closed)").GetComponent<SpriteRenderer>();
            Undo.RecordObject(cover, "Show reference corridor");
            cover.enabled = false;
            Record(cover);

            Pair("Carton 01", "Carton 02", 1515, 558);
            Pair("Carton 03", "Carton 04", 1679, 478);
            Pair("Carton 05", "Carton 06", 1837, 398);
            Single("Carton 07", 2037, 398);
            Single("Carton 08", 2197, 398);

            Glass("Glass 0200", "玻璃120.png", 202, 642, 120, 38);
            Glass("Glass 0440", "玻璃200.png", 440, 630, 200, 51);
            Glass("Glass 0720", "玻璃200.png", 720, 630, 200, 51);
            Glass("Glass 0960", "玻璃200.png", 960, 630, 200, 51);
            Glass("Glass 1440", "玻璃1000.png", 1401, 636, 1000, 50, 2360);
            Glass("Glass 3120", "玻璃160.png", 3082, 631, 160, 50);
            Glass("Glass 4080", "玻璃1000.png", 4070, 634, 1000, 50);

            Conveyor("Conveyor West", 2715, 605);
            Conveyor("Conveyor East", 3285, 605);
            var chair = Find("Rolling Swivel Chair");
            Move(chair, new Vector3(57.4f, 0.625f, 0f));

            var vent = Find("Breakaway Vent");
            Move(vent, new Vector3(2760f / 64f, 281f / 64f, 0f));
            // Root lies on the contact surface; artwork is centered below it.
            Local(Find("Vent Grille"), new Vector3(0f, -20f / 64f, 0f));

            Move(Find("Lower Stair"), PixelCenter(4089, 507, 153, 158));
            Move(Find("Breakaway Middle Stair"), PixelCenter(4329, 307, 136, 136));
            Move(Find("Upper Stair"), PixelCenter(4494, 177, 144, 152));

            var platform = Find("Moving Platform");
            Move(platform, new Vector3(4152.5f / 64f, 283f / 64f, 0f));
            var platformVisual = platform.GetComponentInChildren<SpriteRenderer>();
            Local(platformVisual.transform, new Vector3(0f, -21f / 64f, 0f));
            Scale(platformVisual.transform, Vector3.one);
            var platformData = new SerializedObject(platform.GetComponent<PlatformSurface2D>());
            platformData.FindProperty("travel").vector2Value = new Vector2(4.5f, 0f);
            platformData.FindProperty("secondsPerLeg").floatValue = 2.4f;
            platformData.ApplyModifiedProperties();
            Record(platform.GetComponent<PlatformSurface2D>());
            var platformBox = platform.GetComponent<BoxCollider2D>();
            Undo.RecordObject(platformBox, "Match moving platform width");
            platformBox.size = new Vector2(123f / 64f, 12f / 64f);
            Record(platformBox);

            Lamp("West Tube", 2872f / 64f, 230f / 64f, 2.828125f);
            Lamp("East Tube", 3390f / 64f, 230f / 64f, 2.828125f);
            Lamp("Elevator Tube", 77.890625f, 11.046875f, 2.203125f);

            foreach (string name in new[] { "Start", "Office Checkpoint", "Stairwell Checkpoint" })
            {
                var point = Find(name);
                float x = name == "Stairwell Checkpoint" ? 63f : point.position.x;
                Move(point, new Vector3(x, 1.390625f, point.position.z));
            }
            var runner = scene.GetRootGameObjects().Single(g => g.name == "Runner").transform;
            Move(runner, new Vector3(runner.position.x, 1.585f, 0f));
            Physics2D.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            string report = JsonConvert.SerializeObject(new
            {
                scene = scene.path,
                reference = "Assets/Import/第一關/第一關.png",
                pixelsPerUnit = 64,
                groundTop = 0.625f,
                cartonGroups = 5,
                movingPlatformTravel = 4.5f,
                mechanismsPreserved = new[] { "contact tunnel reveal", "carton crumble", "breakaway vent and stair", "falling lights", "conveyor animation", "rolling chair", "checkpoints", "narrative", "elevator scene transition" }
            }, Formatting.Indented);
            File.WriteAllText(Folder + "changes.json", report);
            return report;
        }
        catch
        {
            Undo.RevertAllDownToGroup(group);
            throw;
        }
    }

    private static Transform Find(string name) => root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
    private static void Record(UnityEngine.Object target) => PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    private static void Move(Transform target, Vector3 position)
    {
        Undo.RecordObject(target, "Align reference position");
        target.position = position;
        Record(target);
    }
    private static void Local(Transform target, Vector3 position)
    {
        Undo.RecordObject(target, "Align reference visual");
        target.localPosition = position;
        Record(target);
    }
    private static void Scale(Transform target, Vector3 scale)
    {
        Undo.RecordObject(target, "Match reference dimensions");
        target.localScale = scale;
        Record(target);
    }
    private static Vector3 PixelCenter(float x, float y, float width, float height) => new Vector3((x + width * 0.5f) / 64f, (720f - y - height * 0.5f) / 64f, 0f);
    private static Sprite SpriteAt(string relative) => AssetDatabase.LoadAllAssetsAtPath(Art + relative).OfType<Sprite>().First();

    private static void Pair(string first, string second, float x, float y)
    {
        Carton(first, "紙箱.png", x, y, 85);
        var unused = Find(second).gameObject;
        Undo.RecordObject(unused, "Use paired carton artwork");
        unused.SetActive(false);
        Record(unused);
    }
    private static void Single(string name, float x, float y) => Carton(name, "紙箱2.png", x, y, 45);
    private static void Carton(string name, string art, float x, float y, float width)
    {
        var t = Find(name);
        Move(t, PixelCenter(x, y, width, 40));
        var visual = t.GetComponentInChildren<SpriteRenderer>(true);
        Undo.RecordObject(visual, "Use imported carton artwork");
        visual.sprite = SpriteAt(art);
        Record(visual);
        Scale(visual.transform, Vector3.one);
        var box = t.GetComponent<BoxCollider2D>();
        Undo.RecordObject(box, "Match carton support");
        box.size = new Vector2(width / 64f, 40f / 64f);
        Record(box);
    }
    private static void Glass(string name, string art, float x, float y, float width, float height, float end = float.PositiveInfinity)
    {
        var t = Find(name);
        Move(t, PixelCenter(x, y, width, height));
        var renderer = t.GetComponent<SpriteRenderer>();
        Undo.RecordObject(renderer, "Match glass artwork");
        renderer.sprite = SpriteAt("Glass/" + art);
        Record(renderer);
        var box = t.GetComponent<BoxCollider2D>();
        Undo.RecordObject(box, "Match glass hazard to floor");
        float right = Mathf.Min(x + width, end);
        float left = x + 3f;
        box.size = new Vector2((right - left - 3f) / 64f, 30f / 64f);
        Vector2 center = new Vector2((left + right - 3f) / 128f, 55f / 64f);
        box.offset = center - (Vector2)t.position;
        Record(box);
    }
    private static void Conveyor(string name, float x, float y)
    {
        var t = Find(name);
        Move(t, new Vector3((x + 170f) / 64f, (720f - y) / 64f, 0f));
        var visual = t.GetComponentInChildren<SpriteRenderer>();
        Scale(visual.transform, Vector3.one);
        Local(visual.transform, new Vector3(0f, -40f / 64f, 0f));
        var box = t.GetComponent<BoxCollider2D>();
        Undo.RecordObject(box, "Match conveyor contact surface");
        // The upper arc is a handrail. The walking deck is 45 pixels below it.
        box.size = new Vector2(340f / 64f, 32f / 64f);
        box.offset = new Vector2(0f, -61f / 64f);
        Record(box);
    }
    private static void Lamp(string name, float x, float y, float distance)
    {
        var t = Find(name);
        Move(t, new Vector3(x, y, 0f));
        var lamp = t.GetComponent<StageFallingLight>();
        var data = new SerializedObject(lamp);
        data.FindProperty("dropDistance").floatValue = distance;
        data.ApplyModifiedProperties();
        Record(lamp);
    }
}
