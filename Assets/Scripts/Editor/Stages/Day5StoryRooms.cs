using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using OverMyDeadBody.Abilities;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using B = OverMyDeadBody.Editor.Day3ReferenceBuilder;

namespace OverMyDeadBody.Editor
{
    // Day 5 story rooms L4-S1～S5 (web rooms-easy.json): an empty platform, 廖伯 and a dialogue area from the web talk's x to the exit.
    // Lines live in story-script.json (stage Day5). The boss rooms (L4-C, L4-B, L4-B2) and L4-S6 wait for the boss (Chris 2026-12-04).
    // 廖伯 is the station master (Jimmy's 角色/捷運站長 talk frames), looping them while a dialogue plays. S1 and S5 carry
    // the 4-0 / 4-21 paintings (Day5RoomArt); S2～S4 stay grey until theirs arrive.
    public static class Day5StoryRooms
    {
        public const string NpcFrames = "Assets/Import/角色/捷運站長/frames";
        private const string NpcName = "廖伯", OldNpcName = "廖伯 (Placeholder)", AreaName = "Talk Area";
        // In the 512 px frames he stands from y 41 to 474 (top-down): his feet sit 38 px above the bottom edge.
        private const float FrameTop = 41f / 512f, FrameFeet = 474f / 512f;
        private static readonly Regex Playable = new(@"^L4-(\d+|S[1-5])$");
        private const float Px = 1f / 64f; // web px → Unity units (40 px tile = 0.625)

        internal static bool IsStory(string id) => id.StartsWith("L4-S", StringComparison.Ordinal);
        internal static string[] RoomIds(IEnumerable<JObject> order) => order.Select(o => (string)o["id"]).Where(id => Playable.IsMatch(id)).ToArray();

        // Adds the story rooms to the saved Day5 scene without a rebuild, so hand edits in the other rooms stay.
        [MenuItem("Over My Dead Body/Day 5/Insert Story Rooms (S1～S5)")]
        public static string Insert()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            var scene = SceneManager.GetSceneByPath(Day5Builder.ScenePath);
            bool alreadyOpen = scene.isLoaded;
            if (alreadyOpen && scene.isDirty) throw new InvalidOperationException("Save Day5 before inserting the story rooms.");
            var original = SceneManager.GetActiveScene();
            if (!alreadyOpen) scene = EditorSceneManager.OpenScene(Day5Builder.ScenePath, OpenSceneMode.Additive);
            try
            {
                B.PrepareShared();
                var order = JArray.Parse(File.ReadAllText(Day5Builder.DataPath)).Children<JObject>().ToList();
                var all = order.ToDictionary(o => (string)o["id"]);
                string[] ids = RoomIds(order);
                Transform map = Find<LevelWorldState>(scene).Single().transform;
                var rooms = map.GetComponentsInChildren<Day3Room>(true).ToDictionary(r => r.id);
                int added = 0;
                for (int i = 0; i < ids.Length; i++)
                {
                    if (rooms.ContainsKey(ids[i])) continue;
                    var room = Day5Builder.BuildRoom(all[ids[i]], i, ids, order);
                    room.transform.SetParent(map, false);
                    rooms[ids[i]] = room.GetComponent<Day3Room>();
                    added++;
                }
                var list = ids.Select(id => rooms[id]).ToArray();
                Relink(scene, list);
                Dress(scene, list, all);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + Day5Builder.ScenePath);
                string report = $"Day5 story rooms: {added} added, {list.Length} rooms in order {string.Join(" ", ids)}";
                Debug.Log(report);
                return report;
            }
            finally
            {
                if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true);
                if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            }
        }

        // Rooms side by side in web order, each right exit to the next one; the route, camera and start follow the order.
        private static void Relink(Scene scene, Day3Room[] rooms)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                var data = rooms[i];
                string next = i + 1 < rooms.Length ? rooms[i + 1].id : null;
                Undo.RecordObject(data.transform, "Relink"); data.transform.position = new Vector3(i * Day3Room.Size.x, 0f, 0f);
                data.at = new Vector2Int(i, 0);
                data.exits = new List<Day3Room.Exit> { new() { side = "right", target = next } };
                EditorUtility.SetDirty(data);
                var exit = data.transform.Find("right Exit")?.GetComponent<Day3RoomExit>();
                if (exit == null) throw new InvalidDataException(data.id + " has no right exit.");
                B.Set(exit, "targetRoom", next ?? "");
            }
            var route = Find<Day3Route>(scene).Single();
            var so = new SerializedObject(route); var array = so.FindProperty("rooms"); array.arraySize = rooms.Length;
            for (int i = 0; i < rooms.Length; i++)
            {
                array.GetArrayElementAtIndex(i).FindPropertyRelative("data").objectReferenceValue = rooms[i];
                array.GetArrayElementAtIndex(i).FindPropertyRelative("spawn").objectReferenceValue = rooms[i].transform.Find("Spawn");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Transform start = rooms[0].transform.Find("Spawn");
            B.Set(route.GetComponent<LevelProgressController>(), "start", start);
            route.transform.position = start.position;
            var camera = Find<RoomCameraController>(scene).Single();
            camera.Configure(route.transform, rooms.Select(r => new RoomCameraController.RoomFrame(r.id, r.transform, new Rect(Vector2.zero, Day3Room.Size), r.at)).ToArray());
            Vector3 first = rooms[0].transform.position + (Vector3)(Day3Room.Size * 0.5f);
            camera.transform.position = new Vector3(first.x, first.y, camera.transform.position.z);
            EditorUtility.SetDirty(camera);
        }

        // 廖伯 and the talk area in each story room, wired to the scene's Day5 Story.
        internal static void Dress(Scene scene, Day3Room[] rooms, IReadOnlyDictionary<string, JObject> web)
        {
            var story = StoryNarrativeInstaller.InstallDay5InScene(scene);
            var runner = Find<RunnerAnimator>(scene).Single().GetComponent<SpriteRenderer>();
            var frames = Directory.GetFiles(NpcFrames, "*.png").OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => AssetDatabase.LoadAllAssetsAtPath(f.Replace('\\', '/')).OfType<Sprite>().FirstOrDefault()).ToArray();
            if (frames.Length == 0 || frames.Any(f => f == null)) throw new InvalidDataException("No sprites in " + NpcFrames);
            var sprite = frames[0];
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NarrativeInstaller.FontPath);
            foreach (var room in rooms.Where(r => IsStory(r.id)))
            {
                var data = web[room.id];
                Day5RoomArt.Apply(room);
                foreach (string name in new[] { NpcName, OldNpcName, AreaName })
                    if (room.transform.Find(name) is Transform old) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var npc = data["npc"];
                var body = new GameObject(NpcName, typeof(SpriteRenderer));
                body.transform.SetParent(room.transform, false);
                var view = body.GetComponent<SpriteRenderer>();
                view.sprite = sprite; view.sharedMaterial = B.SpriteMaterial; view.flipX = ((int?)npc["face"] ?? -1) < 0;
                view.sortingLayerID = runner.sortingLayerID; view.sortingOrder = runner.sortingOrder - 2;
                float tall = sprite.bounds.size.y * (FrameFeet - FrameTop), scale = runner.bounds.size.y * 1.05f / tall;
                body.transform.localScale = Vector3.one * scale;
                float feet = (720f - (float)npc["y"]) * Px;
                body.transform.localPosition = new Vector3((float)npc["x"] * Px, feet - (sprite.bounds.max.y - sprite.bounds.size.y * FrameFeet) * scale, 0f);
                var loop = body.AddComponent<StageSpriteLoop>();
                var anim = new SerializedObject(loop); var list = anim.FindProperty("frames"); list.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                anim.FindProperty("framesPerSecond").floatValue = 1000f / 110f; // preview.gif: 110 ms a frame
                anim.FindProperty("playOnEnable").boolValue = false; anim.ApplyModifiedPropertiesWithoutUndo();
                body.AddComponent<Day5StationMaster>();

                var tag = new GameObject("Name", typeof(TextMeshPro));
                tag.transform.SetParent(room.transform, false);
                tag.transform.localPosition = new Vector3((float)npc["x"] * Px, feet + tall * scale + 0.3f, 0f);
                tag.transform.SetParent(body.transform, true);
                var text = tag.GetComponent<TextMeshPro>();
                text.text = "廖伯"; text.font = font; text.fontSize = 3f; text.alignment = TextAlignmentOptions.Center;
                text.color = new Color(1f, 0.93f, 0.75f); text.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
                text.GetComponent<MeshRenderer>().sortingLayerID = runner.sortingLayerID; text.GetComponent<MeshRenderer>().sortingOrder = runner.sortingOrder + 5;

                // Web: the talk starts once Jim reaches talk.at; the area runs from there to the exit, floor to ceiling.
                float at = (float?)data["talks"]?[0]?["at"] ?? 0f, left = at * Px, right = Day3Room.Size.x - 0.4f;
                var area = new GameObject(AreaName, typeof(BoxCollider2D), typeof(LevelNarrativeTrigger));
                area.transform.SetParent(room.transform, false);
                area.transform.localPosition = new Vector3((left + right) * 0.5f, 3.125f + 3.75f, 0f);
                var box = area.GetComponent<BoxCollider2D>(); box.isTrigger = true; box.size = new Vector2(right - left, 7.5f);
                var trigger = area.GetComponent<LevelNarrativeTrigger>();
                B.Set(trigger, "story", story);
                B.Set(trigger, "entryId", "day5.s" + room.id.Substring(4));
            }
        }

        private static T[] Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
    }
}
