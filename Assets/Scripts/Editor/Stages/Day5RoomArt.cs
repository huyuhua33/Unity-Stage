using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using B = OverMyDeadBody.Editor.Day3ReferenceBuilder;

namespace OverMyDeadBody.Editor
{
    // Import settings for the Day5 metro art (Drive「第四關」): 64 px = 1 unit, centre pivot, no compression.
    public sealed class Day5AssetPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Day5RoomArt.Import + "/", StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            if (importer.importSettingsMissing == false && importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Multiple) return; // sliced by Day5RoomArt
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = Day5RoomArt.PixelsPerUnit; importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true; importer.maxTextureSize = 4096;
            var s = new TextureImporterSettings(); importer.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect; s.spriteAlignment = (int)SpriteAlignment.Center; importer.SetTextureSettings(s);
        }
    }

    // Day5 metro rooms L4-1～L4-20: background + foreground paintings, then every object in placements.json hung on the
    // mechanism in its cells so it follows the world state (sober/drunk), breaks with it, and opens with it.
    // Breakable walls and floors break one tile at a time in the game, so their art is cut into 40 px tiles.
    // Trains and the short car ride their Day5Train (frames, clipped to the room), bins switch between the sober picture
    // and the drunk walk loop, sensor gates and timed shutters play their 逐格 open/close frames, the 4-4 cart carries its
    // folded picture (the Unity cart does not telescope).
    public static class Day5RoomArt
    {
        public const string Import = "Assets/Import/D5";
        public const float PixelsPerUnit = 64f;
        private const string Layers = Import + "/拆圖層", Frames = Import + "/逐格", Artwork = "Imported Room Art";
        private const float T = Day3Room.TileSize, H = 720f;
        private static readonly string[] Placeholders = { "Surface", "Boards", "Seam", "Bin", "Visual", "Existing Glass", "Sensor Field", "Fixture", "Red LED", "Rail", "Live Edge", "Belt" };
        private static readonly string[] Sliced = { "可撞碎牆", "易碎地面" };
        // Solid wall drawn where the other world has a board wall (generated with Codex from the room paintings, 40×40).
        private const string SolidWall = Import + "/生成/實心牆_40x40.png";
        // Board walls: three damaged tiles (Codex, same palette) so a smashable wall never reads as solid; picked per cell.
        private static readonly string[] BrokenWall = { Import + "/生成/可破壞牆_a_40x40.png", Import + "/生成/可破壞牆_b_40x40.png", Import + "/生成/可破壞牆_c_40x40.png" };
        // Story rooms drawn by Jimmy (Drive 拆圖層): 4-0 before 4-1 is S1, 4-21 after 4-20 is S5.
        // S2～S4 have no painting yet and borrow 4-0 (Chris 2026-12-04).
        private static readonly Dictionary<string, string> StoryArt = new() { ["L4-S1"] = "4-0", ["L4-S2"] = "4-0", ["L4-S3"] = "4-0", ["L4-S4"] = "4-0", ["L4-S5"] = "4-21" };
        private static readonly HashSet<JObject> handled = new();
        private static readonly Regex CellName = new(@"\((\d+),(\d+)\)");
        private static JArray placements;
        private static Material material;

        [MenuItem("Over My Dead Body/Day 5/Rebuild With Imported Art")]
        public static void Rebuild() => Debug.Log(Day5Builder.Build());
        public static void BatchBuildAndCapture() { Rebuild(); Capture(); }

        // One 1280×720 picture per room, sober and drunk, in verification/day5-art (for checking the art against the colliders).
        [MenuItem("Over My Dead Body/Day 5/Capture Room Previews")]
        public static void Capture()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Day5Builder.ScenePath);
            const string dir = "verification/day5-art";
            Directory.CreateDirectory(dir);
            var go = new GameObject("Preview Camera"); var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = Day3Room.Size.y * 0.5f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var rooms = UnityEngine.Object.FindObjectsByType<Day3Room>(FindObjectsInactive.Include).OrderBy(r => r.transform.position.x).ToArray();
            foreach (bool drunk in new[] { false, true })
            foreach (var room in rooms)
            {
                foreach (var w in room.GetComponentsInChildren<WorldStageObject>(true))
                {
                    var so = new SerializedObject(w); var content = (GameObject)so.FindProperty("content").objectReferenceValue;
                    int min = so.FindProperty("minimumGrade").intValue, max = so.FindProperty("maximumGrade").intValue, g = drunk ? 1 : 0;
                    if (content != null) content.SetActive(g >= min && g <= max);
                }
                Vector3 c = room.transform.position + (Vector3)(Day3Room.Size * 0.5f);
                go.transform.position = new Vector3(c.x, c.y, -10f);
                cam.Render(); cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes($"{dir}/{room.id}{(drunk ? "_drunk" : "")}.png", tex.EncodeToPNG());
            }
            UnityEngine.Object.DestroyImmediate(go); rt.Release();
            Debug.Log($"Day5 previews: {rooms.Length} rooms → {dir}");
        }

        internal static void Apply(Day3Room room)
        {
            if (!room.id.StartsWith("L4-", StringComparison.Ordinal)) return;
            string level = StoryArt.TryGetValue(room.id, out var drawn) ? drawn : room.id.Substring(1);
            string folder = $"{Layers}/{level}";
            if (!AssetDatabase.IsValidFolder(folder)) { Debug.LogWarning($"Day5 art: {folder} is missing, {room.id} stays grey."); return; }
            material ??= AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/Day3/Day3Sprites.mat");
            placements ??= JArray.Parse(File.ReadAllText($"{Layers}/placements.json"));

            foreach (Transform child in room.transform.Cast<Transform>().ToArray())
                if (child.name is "Grid" or "Backdrop" or "Existing Room Artwork" or Artwork) UnityEngine.Object.DestroyImmediate(child.gameObject);
            Transform art = NewChild(room.transform, Artwork);
            Draw(art, "Background", Read($"{folder}/background.png"), Day3Room.Size * 0.5f, -100);
            Draw(art, "Foreground", Read($"{folder}/foreground.png"), Day3Room.Size * 0.5f, -20);

            // Fixed terrain and the third rail are in the paintings.
            foreach (Transform t in room.staticLayers.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("# ", StringComparison.Ordinal) || t.name.StartsWith("Third Rail ", StringComparison.Ordinal)) HidePlaceholders(t);

            var cells = Cells(room);
            handled.Clear();
            var mine = placements.Children<JObject>().Where(o => (string)o["level"] == level).ToList();
            DressTrains(room, mine);
            DressShutters(room);
            DressGates(room, art, mine);
            int dressed = 0, skipped = 0;
            foreach (JObject p in placements.Children<JObject>().Where(o => (string)o["level"] == level))
                if (Place(room, art, folder, p, cells)) dressed++; else skipped++;
            Debug.Log($"Day5 art {room.id}: {dressed} objects dressed, {skipped} left for later.");
        }

        private static bool Place(Day3Room room, Transform art, string folder, JObject p, Dictionary<(int, int), List<Transform>> cells)
        {
            string kind = (string)p["kind"], state = (string)p["state"], file = (string)p["file"], anim = (string)p["animation"];
            if (handled.Contains(p)) return true;
            if (kind is "下軌四節列車" or "上軌短車" || state.StartsWith("timed_", StringComparison.Ordinal) || (state == "sensor_on" && kind == "感應閘門")) return false;
            if (kind == "伸縮台車" && !file.Contains("收合")) return true; // the stretched picture: the cart never stretches here
            int order = (int?)p["z"] == 0 ? -50 : 2;
            Vector2 center = Px((float)p["center_x"], (float)p["center_y"]);
            Sprite sprite = Read($"{folder}/{file}");
            var spots = (p["cells"] as JArray ?? new JArray()).Select(c => ((int)c[0], (int)c[1])).ToArray();
            // Bins come without cells: find the bin tile under the picture.
            if (spots.Length == 0 && kind == "垃圾桶")
                spots = new[] { ((int)p["center_x"] / 40, ((int)p["y"] + (int)p["height"] - 1) / 40) };
            if (spots.Length == 0 && kind == "伸縮台車") spots = new[] { ((int)p["x"] / 40, (int)p["y"] / 40) };
            var targets = spots.SelectMany(c => cells.TryGetValue(c, out var list) ? list : new List<Transform>()).Where(t => Fits(room, t, state)).Distinct().ToList();
            // The board-wall picture is drawn "A/B" (both worlds), but where the other world has a solid wall instead
            // (4-1: bricks while drunk) that wall must not look breakable: it gets the plain solid-wall tile.
            if (kind == "可撞碎牆")
            {
                foreach (var t in targets.Where(t => t.GetComponent<Day5Breakable>() == null))
                {
                    HidePlaceholders(t);
                    var (sx, sr) = Cell(t);
                    Draw(t, "實心牆", Read(SolidWall), Px(sx * 40 + 20, sr * 40 + 20), order);
                }
                targets.RemoveAll(t => t.GetComponent<Day5Breakable>() == null);
                if (targets.Count == 0) return true;
            }
            if (kind == "垃圾桶" && targets.Select(t => t.GetComponent<Day5Bin>()).FirstOrDefault(b => b != null) is { } bin) { BindBin(bin, state, sprite, anim); return true; }

            if (targets.Count == 0)
            {
                // Decoration (benches, signs, bins with no tile): stays put, shown in the world state it is drawn for.
                Transform holder = state is "A" or "B" ? StateHolder(art, $"{kind} {p["group"]}", state == "B") : art;
                Animate(Draw(holder, kind, sprite, center, order), anim);
                return true;
            }
            foreach (var t in targets) HidePlaceholders(t);
            if (Sliced.Contains(kind))
            {
                Sprite[] tiles = Slice($"{folder}/{file}", (int)p["width"], (int)p["height"]);
                int left = (int)p["x"], top = (int)p["y"], columns = (int)p["width"] / 40;
                foreach (var t in targets)
                {
                    var (cx, cr) = Cell(t);
                    int i = (cr * 40 - top) / 40 * columns + (cx * 40 - left) / 40;
                    if (i < 0 || i >= tiles.Length) continue;
                    Sprite tile = kind == "可撞碎牆" ? Read(BrokenWall[(cx * 2 + cr) % BrokenWall.Length]) : tiles[i];
                    Draw(t, kind, tile, Px(cx * 40 + 20, cr * 40 + 20), order);
                }
                return true;
            }
            // One picture per mechanism: hang it on the first tile of each world-state layer it covers.
            foreach (var t in targets.GroupBy(Layer).Select(g => g.OrderBy(t => Cell(t)).First()))
            {
                // A sober-only or drunk-only picture on a tile that exists in both worlds (the bin box) switches by itself.
                Transform parent = Layer(t) == 0 && state is "A" or "B" ? StateHolder(t, kind, state == "B") : t;
                var renderer = Draw(parent, kind, sprite, center, order);
                if (kind == "電動步道") renderer.flipX = t.name.StartsWith("< ", StringComparison.Ordinal);
                Animate(renderer, anim);
            }
            return true;
        }

        // Each train gets its line's picture (a room's own placement, else the blue-green line; the 320 px car is the short car).
        // The picture is drawn whole and cut at the room's edges by the room mask, so it slides in and out of the room.
        private static void DressTrains(Day3Room room, List<JObject> mine)
        {
            foreach (var train in room.GetComponentsInChildren<Day5Train>(true))
            {
                var so = new SerializedObject(train);
                bool shortCar = so.FindProperty("length").floatValue < 600f;
                string kind = shortCar ? "上軌短車" : "下軌四節列車";
                var own = mine.Where(o => (string)o["kind"] == kind).ToList();
                string anim = (string)own.FirstOrDefault()?["animation"] ?? (shortCar ? "上軌短車_320x120" : "下軌四節列車_藍綠線_1100x120");
                var frames = LoadFrames(anim);
                if (frames.Length == 0) { Debug.LogWarning($"Day5 art: no frames for {anim}"); continue; }
                var renderer = NewChild(train.transform.parent, train.name + " Art").gameObject.AddComponent<SpriteRenderer>();
                renderer.sharedMaterial = material; renderer.sortingOrder = 30; renderer.sprite = frames[0]; renderer.enabled = false;
                renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                so.FindProperty("art").objectReferenceValue = renderer;
                SetFrames(so, "frames", frames);
                so.FindProperty("framesPerSecond").floatValue = Fps(anim);
                so.ApplyModifiedPropertiesWithoutUndo();
                foreach (var o in own) handled.Add(o);
            }
        }

        // 定時鐵捲門: the 開到關 frames (open → shut) follow how far the steel is down. The housing is the cell above the door,
        // so its centre is 20 px above the door's top: exactly the frame's top padding.
        private static void DressShutters(Day3Room room)
        {
            foreach (var shutter in room.GetComponentsInChildren<Day3Shutter>(true))
            {
                var so = new SerializedObject(shutter);
                int reach = Mathf.RoundToInt(so.FindProperty("reach").floatValue * PixelsPerUnit);
                string anim = $"定時鐵捲門_直向_40x{reach}/開到關";
                var frames = LoadFrames(anim);
                if (frames.Length == 0) { Debug.LogWarning($"Day5 art: no frames for {anim}"); continue; }
                var anchor = NewChild(shutter.transform, "Shutter Art");
                var visual = NewChild(anchor, "Frames").gameObject.AddComponent<SpriteRenderer>();
                visual.sharedMaterial = material; visual.sortingOrder = 6; visual.sprite = frames[0];
                if (shutter.transform.Find("Lip") is { } lip) lip.gameObject.SetActive(false);
                ((SpriteRenderer)so.FindProperty("steel").objectReferenceValue).enabled = false;
                ((SpriteRenderer)so.FindProperty("warnLight").objectReferenceValue).enabled = false;
                so.FindProperty("frameVisual").objectReferenceValue = visual;
                so.FindProperty("restFrame").objectReferenceValue = frames[0];
                SetFrames(so, "extensionFrames", frames);
                SetFrames(so, "closedFrames", new[] { frames[^1] });
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 感應閘門: one picture per gate placement playing 關到開 when its circuit senses, and back when it stops.
        private static void DressGates(Day3Room room, Transform art, List<JObject> mine)
        {
            var built = new Dictionary<JObject, Day3GateVisual>();
            foreach (var circuit in room.GetComponentsInChildren<Day3Circuit>(true))
            {
                var so = new SerializedObject(circuit); var gates = so.FindProperty("gates");
                for (int i = 0; i < gates.arraySize; i++)
                {
                    var gate = gates.GetArrayElementAtIndex(i);
                    if (gate.FindPropertyRelative("bridge").boolValue || gate.FindPropertyRelative("content").objectReferenceValue is not GameObject content) continue;
                    if (!CellName.IsMatch(content.name)) continue;
                    var cell = Cell(content.transform);
                    var p = mine.FirstOrDefault(o => (string)o["kind"] == "感應閘門" && (string)o["state"] == "sensor_off" && (o["cells"] as JArray ?? new JArray()).Any(c => (int)c[0] == cell.Item1 && (int)c[1] == cell.Item2));
                    if (p == null) continue;
                    if (!built.TryGetValue(p, out var visual))
                    {
                        var frames = LoadFrames((string)p["animation"]);
                        if (frames.Length == 0) continue;
                        var renderer = Draw(art, "感應閘門", frames[0], Px((float)p["center_x"], (float)p["center_y"]), 2);
                        visual = built[p] = renderer.gameObject.AddComponent<Day3GateVisual>();
                        var anim = new SerializedObject(visual); SetFrames(anim, "loweringFrames", frames); anim.ApplyModifiedPropertiesWithoutUndo();
                        handled.Add(p);
                        foreach (var on in mine.Where(o => (string)o["kind"] == "感應閘門" && (string)o["state"] == "sensor_on" && (int)o["x"] == (int)p["x"] && (int)o["y"] == (int)p["y"])) handled.Add(on);
                    }
                    HidePlaceholders(content.transform);
                    gate.FindPropertyRelative("visual").objectReferenceValue = visual;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 垃圾桶: the sober picture while it is a box, the drunk walk loop while it is a monster, on the bin's own body.
        private static void BindBin(Day5Bin bin, string state, Sprite sprite, string anim)
        {
            var so = new SerializedObject(bin);
            var renderer = (SpriteRenderer)so.FindProperty("art").objectReferenceValue;
            if (renderer == null)
            {
                var visual = (Transform)so.FindProperty("visual").objectReferenceValue;
                HidePlaceholders(visual);
                if (so.FindProperty("legs").objectReferenceValue is GameObject legs) { legs.SetActive(false); so.FindProperty("legs").objectReferenceValue = null; }
                renderer = NewChild(visual, "Bin Art").gameObject.AddComponent<SpriteRenderer>();
                renderer.sharedMaterial = material; renderer.sortingOrder = 3; renderer.sprite = sprite;
                renderer.transform.localPosition = new Vector3(0f, sprite.bounds.size.y * 0.5f, 0f);
                so.FindProperty("art").objectReferenceValue = renderer;
            }
            if (state == "B")
            {
                var frames = LoadFrames(anim);
                SetFrames(so, "drunk", frames.Length > 0 ? frames : new[] { sprite });
                so.FindProperty("framesPerSecond").floatValue = Fps(anim);
            }
            else { so.FindProperty("sober").objectReferenceValue = sprite; renderer.sprite = sprite; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Sprite[] LoadFrames(string anim)
        {
            if (string.IsNullOrEmpty(anim)) return Array.Empty<Sprite>();
            string dir = $"{Frames}/{anim}/frames";
            if (!AssetDatabase.IsValidFolder(dir)) return Array.Empty<Sprite>();
            return Directory.GetFiles(dir, "*.png").OrderBy(f => f, StringComparer.Ordinal).Select(f => Read(f.Replace("\\", "/"))).ToArray();
        }
        private static float Fps(string anim)
        {
            string meta = $"{Frames}/{anim}/animation.json";
            float ms = File.Exists(meta) ? (float?)JObject.Parse(File.ReadAllText(meta))["frame_duration_ms"] ?? 100f : 100f;
            return 1000f / Mathf.Max(ms, 16f);
        }
        private static void SetFrames(SerializedObject so, string field, Sprite[] frames)
        {
            var list = so.FindProperty(field); list.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
        }

        // Which tiles of this cell the picture belongs to: A = sober, B = drunk, everything else = both.
        private static bool Fits(Day3Room room, Transform t, string state) =>
            state == "A" ? !t.IsChildOf(room.drunkLayers.transform) : state != "B" || !t.IsChildOf(room.soberLayers.transform);
        private static int Layer(Transform t) => t.parent != null && t.parent.name == "Content" ? (t.parent.parent.name.StartsWith("Drunk", StringComparison.Ordinal) ? 2 : 1) : 0;

        // Every named mechanism in the room by the cell in its name, "# (19,8)", "Board Wall X (19,8)", "Cart (5,10) ×4" …
        private static Dictionary<(int, int), List<Transform>> Cells(Day3Room room)
        {
            var map = new Dictionary<(int, int), List<Transform>>();
            foreach (Transform layer in new[] { room.staticLayers.transform, room.soberLayers.transform, room.drunkLayers.transform })
            foreach (Transform t in layer.GetComponentsInChildren<Transform>(true))
            {
                if (t == layer || t.name == "Content" || t.name.StartsWith("Sober ", StringComparison.Ordinal) || t.name.StartsWith("Drunk ", StringComparison.Ordinal)) continue;
                if (t.parent != layer && t.parent.name != "Content") continue;
                if (!CellName.IsMatch(t.name)) continue;
                var (x, r) = Cell(t);
                int width = t.TryGetComponent<BoxCollider2D>(out var box) && !box.isTrigger ? Mathf.Max(1, Mathf.RoundToInt(box.size.x / T)) : 1;
                for (int i = 0; i < width; i++)
                {
                    if (!map.TryGetValue((x + i, r), out var list)) map[(x + i, r)] = list = new List<Transform>();
                    list.Add(t);
                }
            }
            return map;
        }
        private static (int, int) Cell(Transform t) { var m = CellName.Match(t.name); return (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)); }

        private static void HidePlaceholders(Transform t)
        {
            // Cleared, not just disabled: a broken board wall re-enables every renderer when the room restarts.
            foreach (var r in t.GetComponentsInChildren<SpriteRenderer>(true))
                if (Placeholders.Contains(r.name)) { r.sprite = null; r.enabled = false; }
        }

        private static Transform StateHolder(Transform parent, string name, bool drunk)
        {
            var observer = NewChild(parent, (drunk ? "Drunk " : "Sober ") + name);
            var content = NewChild(observer, "Content");
            var state = observer.gameObject.AddComponent<WorldStageObject>();
            B.Set(state, "content", content.gameObject); B.Set(state, "minimumGrade", drunk ? 1 : 0); B.Set(state, "maximumGrade", drunk ? 1 : 0);
            content.gameObject.SetActive(!drunk);
            return content;
        }

        // Room pixels (origin top-left, y down) → room units.
        private static Vector2 Px(float x, float y) => new(x / PixelsPerUnit, (H - y) / PixelsPerUnit);

        private static SpriteRenderer Draw(Transform parent, string name, Sprite sprite, Vector2 roomCenter, int order)
        {
            var renderer = NewChild(parent, name).gameObject.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = material; renderer.sortingOrder = order; renderer.sprite = sprite;
            Vector3 roomPosition = new(roomCenter.x - sprite.bounds.center.x, roomCenter.y - sprite.bounds.center.y, 0f);
            Transform room = parent.GetComponentInParent<Day3Room>(true).transform;
            Vector3 s = parent.lossyScale;
            renderer.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f);
            renderer.transform.position = room.TransformPoint(roomPosition);
            return renderer;
        }

        // 逐格: frames are bigger than the body (glow padding) and centred on it, so they share the static picture's centre.
        private static void Animate(SpriteRenderer renderer, string anim)
        {
            if (string.IsNullOrEmpty(anim) || Sliced.Any(anim.StartsWith)) return;
            string dir = $"{Frames}/{anim}/frames";
            if (!AssetDatabase.IsValidFolder(dir)) return;
            Sprite[] frames = Directory.GetFiles(dir, "*.png").OrderBy(f => f, StringComparer.Ordinal).Select(f => Read(f.Replace('\\', '/'))).ToArray();
            if (frames.Length == 0) return;
            string meta = $"{Frames}/{anim}/animation.json";
            var info = File.Exists(meta) ? JObject.Parse(File.ReadAllText(meta)) : new JObject();
            if ((string)info["playback"] != "loop") return; // one-shot breaks and gate swings need game hooks first
            float fps = (float?)info["frame_duration_ms"] is float ms && ms > 0f ? 1000f / ms : 10f;
            Vector3 center = renderer.bounds.center;
            renderer.sprite = frames[0];
            renderer.transform.position += center - renderer.bounds.center;
            var loop = renderer.gameObject.AddComponent<StageSpriteLoop>();
            var so = new SerializedObject(loop);
            so.FindProperty("framesPerSecond").floatValue = Mathf.Max(1f, fps);
            var list = so.FindProperty("frames"); list.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Cut a wall/floor picture into 40 px tiles (row-major from its top-left) once, in its import settings.
        private static Sprite[] Slice(string path, int width, int height)
        {
            int columns = width / 40, rows = height / 40;
            string Name(int i) => $"{Path.GetFileNameWithoutExtension(path)}_{i}";
            Sprite[] Load() => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            var existing = Load();
            if (existing.Length != columns * rows || existing.Any(s => !s.name.StartsWith(Path.GetFileNameWithoutExtension(path) + "_", StringComparison.Ordinal)))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.spriteImportMode = SpriteImportMode.Multiple;
                var factory = new SpriteDataProviderFactories(); factory.Init();
                var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
                var rects = new List<SpriteRect>();
                for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                    rects.Add(new SpriteRect { name = Name(r * columns + c), rect = new Rect(c * 40, (rows - 1 - r) * 40, 40, 40), alignment = SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f), spriteID = GUID.Generate() });
                provider.SetSpriteRects(rects.ToArray());
                if (provider.GetDataProvider<ISpriteNameFileIdDataProvider>() is { } ids)
                    ids.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
                provider.Apply();
                importer.SaveAndReimport();
                existing = Load();
            }
            var byName = existing.ToDictionary(s => s.name);
            return Enumerable.Range(0, columns * rows).Select(i => byName.TryGetValue(Name(i), out var s) ? s : null).ToArray();
        }

        private static Sprite Read(string path)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            if (sprites.Length == 0) throw new InvalidDataException("Day5 art: no sprite at " + path);
            return sprites[0];
        }

        private static Transform NewChild(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
