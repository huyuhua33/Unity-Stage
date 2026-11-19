using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace OverMyDeadBody.Editor
{
    // Import settings for everything under the Day 3 art and music folders.
    public sealed class Day3AssetPostprocessor : AssetPostprocessor
    {
        public const string ArtRoot = "Assets/Art/Day3/";
        public const string MapsRoot = ArtRoot + "Maps/";
        public const string PlaceholderRoot = ArtRoot + "Placeholder/";
        public const string MusicRoot = "Assets/Audio/Day3/Music/";
        // StageOne's scale (its art is 64 PPU): a 40 px tile is Day3Room.TileSize units.
        public const float PixelsPerUnit = 64f;
        // Centre-pivot sprites that are drawn as one tile.
        static readonly string[] TileSprites = { "hallu.png", "boxes.png" };

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot, StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            bool placeholder = assetPath.StartsWith(PlaceholderRoot, StringComparison.Ordinal);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = placeholder ? 4f / Day3Room.TileSize : PixelsPerUnit; // white.png: 4 px = 1 tile
            importer.filterMode = placeholder ? FilterMode.Point : FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)(assetPath.StartsWith(MapsRoot, StringComparison.Ordinal)
                ? SpriteAlignment.BottomLeft
                : placeholder || TileSprites.Contains(Path.GetFileName(assetPath))
                    ? SpriteAlignment.Center
                    : SpriteAlignment.BottomCenter);
            importer.SetTextureSettings(settings);
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(MusicRoot, StringComparison.Ordinal)) return;
            var importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            importer.defaultSampleSettings = settings;
            // AudioClip has no loop flag; the scene's music AudioSources loop instead.
        }
    }

    // Builds the playable Day 3 map from chill-loop.json, following the StageOne setup:
    // the Runner prefab with LevelProgressController, LevelTrigger hazards/checkpoints/exit and StageBreakaway boxes.
    public static class Day3Importer
    {
        const string SourcePrefKey = "OverMyDeadBody.Day3.ChillLoopJson";
        const string MapId = "day-3";
        const string ArtRoot = Day3AssetPostprocessor.ArtRoot;
        const string TilesRoot = ArtRoot + "Tiles/";
        const string PrefabRoot = "Assets/Prefabs/Day3/";
        const string RoomPrefabRoot = PrefabRoot + "Rooms/";
        const string RunnerPrefab = "Assets/Prefabs/Runner.prefab";
        const string ScenePath = "Assets/Scenes/Day3.unity";
        const string MusicRoot = Day3AssetPostprocessor.MusicRoot;
        const string SfxRoot = "Assets/Audio/Day3/Sfx/";
        const string FontPath = "Assets/Fonts/Naikai/NaikaiFont-Regular.ttf";
        const int Cols = Day3Room.Columns, Rows = Day3Room.Rows;

        // Grid coordinates are in tiles; T converts them to world units. Prototype px convert at 64 px per unit.
        const float T = Day3Room.TileSize;
        const float PixelsPerTile = 40f;
        static float Px(float pixels) => pixels / Day3AssetPostprocessor.PixelsPerUnit;
        static readonly float BeltSpeed = Px(180f);
        static readonly float PatrolSpeed = Px(110f);
        static readonly float DefaultCartSpeed = Px(120f);
        const float CrumbleDelay = 0.45f, CrumbleRespawn = 2.5f;
        const float RunnerHalfHeight = 0.76f; // the Runner's capsule is 1.48 tall around its pivot
        const string SolidChars = "#CS>";     // what blocks carts and patrols

        enum Kind { Solid, OneWay, Conveyor, Sofa }
        enum ZoneKind { Hazard, Checkpoint, Exit } // mirrors LevelTrigger.Kind

        static readonly Dictionary<char, Kind> TileKinds = new()
        {
            ['#'] = Kind.Solid, ['='] = Kind.OneWay, ['>'] = Kind.Conveyor, ['S'] = Kind.Sofa,
        };
        const string HandledChars = ".#=>S^CDMRP";

        // Debug colours for collision layers whose renderer is off (the painted background shows them).
        static readonly Dictionary<Kind, Color> DebugColors = new()
        {
            [Kind.Solid] = new Color(0f, 1f, 1f, .45f), [Kind.OneWay] = new Color(1f, 1f, 0f, .6f),
            [Kind.Conveyor] = new Color(0f, 1f, 0f, .6f), [Kind.Sofa] = new Color(1f, 0f, 1f, .6f),
        };

        public static string SourcePath
        {
            get => EditorPrefs.GetString(SourcePrefKey, Path.GetFullPath(Path.Combine(
                Application.dataPath, "../../DrunkenRoomStudio/prototype/chill-loop.json")));
            set => EditorPrefs.SetString(SourcePrefKey, value);
        }

        [MenuItem("Over My Dead Body/Day 3/Set chill-loop.json Location…")]
        static void PickSource()
        {
            string path = EditorUtility.OpenFilePanel("chill-loop.json", Path.GetDirectoryName(SourcePath), "json");
            if (!string.IsNullOrEmpty(path)) SourcePath = path;
        }

        [MenuItem("Over My Dead Body/Day 3/Build Rooms and Scene")]
        static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        sealed class RoomBuild
        {
            public GameObject prefab;
            public Vector2Int at;
            public string label;
            public string spawnPath; // path of the respawn point inside the room prefab
        }

        // Returns a report: rooms built and any characters the importer did not understand.
        public static string Build()
        {
            if (!File.Exists(SourcePath))
                throw new FileNotFoundException("Set the location with Over My Dead Body/Day 3/Set chill-loop.json Location…", SourcePath);

            JObject map = JObject.Parse(File.ReadAllText(SourcePath))["maps"].Children<JObject>()
                .FirstOrDefault(m => (string)m["id"] == MapId) ?? throw new InvalidDataException($"No map with id '{MapId}'.");

            Directory.CreateDirectory(RoomPrefabRoot);
            var tiles = new TileSet();
            var objects = new ObjectPrefabs();
            var unknown = new SortedDictionary<char, List<string>>();
            var rooms = new List<RoomBuild>();

            int order = 0;
            foreach (JObject room in map["rooms"].Children<JObject>())
                rooms.Add(BuildRoom(room, ++order, tiles, objects, unknown));

            BuildScene(rooms);

            string report = $"Day 3: built {rooms.Count} rooms and {ScenePath}.";
            if (unknown.Count > 0)
                report += " Unhandled characters: " + string.Join(", ",
                    unknown.Select(kv => $"'{kv.Key}' in {string.Join("/", kv.Value.Distinct())}"));
            return report;
        }

        static RoomBuild BuildRoom(JObject data, int order, TileSet tiles, ObjectPrefabs objects,
            SortedDictionary<char, List<string>> unknown)
        {
            string id = (string)data["id"];
            string[] baseRows = data["tiles"].ToObject<string[]>();
            string[] stageRows = data["stages"]?["1"]?.ToObject<string[]>();
            Validate(id, "tiles", baseRows);
            if (stageRows != null) Validate(id, "stages.1", stageRows);
            var at = new Vector2Int((int)data["at"][0], (int)data["at"][1]);
            string label = id.StartsWith("L") ? id.Substring(1) : id;

            var root = new GameObject($"Room {id}", typeof(Grid));
            root.GetComponent<Grid>().cellSize = new Vector3(T, T, 0f);
            try
            {
                var room = root.AddComponent<Day3Room>();
                room.id = id;
                room.roomName = (string)data["name"];
                room.theme = (string)data["theme"];
                room.at = at;
                room.cartSpeed = (float?)data["cartSpeed"] ?? 0f;
                room.patrol = (string)data["patrol"];
                if (data["exits"] is JObject exits)
                    foreach (var exit in exits.Properties())
                        room.exits.Add(new Day3Room.Exit { side = exit.Name, target = (string)exit.Value });

                AddBackground(root.transform, id, (string)data["background"]);
                var context = new RoomContext(room, baseRows, objects, unknown);
                var groups = new Dictionary<string, Group>
                {
                    ["Static"] = new(root.transform, "Static", tiles, false),
                    ["Sober"] = new(root.transform, "Sober", tiles, true),
                    ["Drunk"] = new(root.transform, "Drunk", tiles, true),
                };

                for (int r = 0; r < Rows; r++)
                for (int x = 0; x < Cols; x++)
                {
                    char sober = baseRows[r][x];
                    char drunk = stageRows == null ? sober : stageRows[r][x] switch { '.' => sober, '_' => '.', var c => c };
                    if (sober == drunk)
                    {
                        Place(groups["Static"], sober, x, r, context);
                    }
                    else
                    {
                        Place(groups["Sober"], sober, x, r, context);
                        Place(groups["Drunk"], drunk, x, r, context);
                    }
                }

                foreach (Group group in groups.Values) group.BuildHazards();
                room.staticLayers = groups["Static"].Root;
                room.soberLayers = groups["Sober"].Root;
                room.drunkLayers = groups["Drunk"].Root;
                if (room.drunkLayers != null) room.drunkLayers.SetActive(false);
                SharedWorldInstaller.ConfigureDay3Room(room);

                Transform spawn = context.Spawn != null ? context.Spawn.Find("Point") : null;
                if (spawn == null) throw new InvalidDataException($"{id} has no P (spawn).");
                AddZone(root.transform, "Room Checkpoint", ZoneKind.Checkpoint, Day3Room.Size * .5f,
                    Day3Room.Size, spawn, order, label);
                AddExitZones(root.transform, room, baseRows);

                string path = $"{RoomPrefabRoot}Room {id}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                return new RoomBuild { prefab = prefab, at = at, label = label, spawnPath = AnimationUtility.CalculateTransformPath(spawn, root.transform) };
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        sealed class RoomContext
        {
            public readonly Day3Room Room;
            public readonly string[] Rows;
            public readonly ObjectPrefabs Objects;
            public readonly SortedDictionary<char, List<string>> Unknown;
            public Transform Spawn;

            public RoomContext(Day3Room room, string[] rows, ObjectPrefabs objects, SortedDictionary<char, List<string>> unknown)
            {
                Room = room; Rows = rows; Objects = objects; Unknown = unknown;
            }
        }

        static void Validate(string id, string field, string[] rows)
        {
            if (rows == null || rows.Length != Rows || rows.Any(row => row.Length != Cols))
                throw new InvalidDataException($"{id}.{field} must be {Rows} rows of {Cols} characters.");
        }

        // x is the column, r the row counted from the top as in the source.
        static void Place(Group group, char c, int x, int r, RoomContext context)
        {
            var cell = new Vector2Int(x, Rows - 1 - r);
            if (c == '.') return;
            if (HandledChars.IndexOf(c) < 0)
            {
                if (!context.Unknown.TryGetValue(c, out var where)) context.Unknown[c] = where = new List<string>();
                where.Add(context.Room.id);
                return;
            }
            if (TileKinds.TryGetValue(c, out Kind kind))
            {
                group.SetTile(kind, cell);
                return;
            }
            if (c == '^')
            {
                group.AddHazard(cell);
                return;
            }

            bool guard = context.Room.patrol == "guard";
            GameObject prefab = c switch
            {
                'C' => context.Objects.CrumbleBox,
                'D' => context.Objects.Bottle,
                'M' => context.Objects.Cart,
                'R' => guard ? context.Objects.Guard : context.Objects.SwivelChair,
                _ => context.Objects.Spawn,
            };
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.Objects);
            instance.transform.localPosition = new Vector3((x + .5f) * T, cell.y * T, 0f); // bottom centre of the cell
            instance.name = $"{prefab.name} ({x},{r})";

            if (c == 'P' && context.Spawn == null) context.Spawn = instance.transform;
            if (c == 'M')
            {
                float speed = context.Room.cartSpeed > 0f ? Px(context.Room.cartSpeed) : DefaultCartSpeed;
                ConfigureShuttle(instance, context.Rows, x, r, ObjectPrefabs.CartWidth, false, speed);
            }
            if (c == 'R')
                ConfigureShuttle(instance, context.Rows, x, r, guard ? ObjectPrefabs.GuardWidth : ObjectPrefabs.ChairWidth, true, PatrolSpeed);
        }

        // Carts turn at the first blocked cell; patrols also turn where the floor ends (prototype rules).
        static void ConfigureShuttle(GameObject instance, string[] rows, int x, int r, float width, bool needsFloor, float speed)
        {
            bool Solid(int c, int row) => c < 0 || c >= Cols || (row >= 0 && row < Rows && SolidChars.IndexOf(rows[row][c]) >= 0);
            bool Free(int c) => !Solid(c, r) && (!needsFloor || Solid(c, r + 1));
            int left = x, right = x;
            while (left - 1 >= 0 && Free(left - 1)) left--;
            while (right + 1 < Cols && Free(right + 1)) right++;
            float centre = x + .5f;
            var so = new SerializedObject(instance.GetComponent<ShuttlePlatform2D>());
            so.FindProperty("speed").floatValue = speed;
            so.FindProperty("leftTravel").floatValue = Mathf.Max(0f, centre - (left + width * .5f)) * T;
            so.FindProperty("rightTravel").floatValue = Mathf.Max(0f, right + 1 - width * .5f - centre) * T;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject AddZone(Transform parent, string name, ZoneKind kind, Vector2 centre, Vector2 size,
            Transform spawn = null, int order = 1, string nextObjective = "")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            var zone = go.AddComponent<LevelTrigger>(); // adds its BoxCollider2D
            var box = go.GetComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = size;
            var so = new SerializedObject(zone);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.FindProperty("spawn").objectReferenceValue = spawn;
            so.FindProperty("checkpointOrder").intValue = order;
            so.FindProperty("nextObjective").stringValue = nextObjective;
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        // An exit with no target ends the day: a thin Exit zone over the open cells on that side.
        static void AddExitZones(Transform parent, Day3Room room, string[] rows)
        {
            foreach (Day3Room.Exit exit in room.exits.Where(e => string.IsNullOrEmpty(e.target)))
            {
                bool vertical = exit.side == "left" || exit.side == "right";
                int line = exit.side switch { "left" => 0, "right" => Cols - 1, "top" => 0, _ => Rows - 1 };
                var open = Enumerable.Range(0, vertical ? Rows : Cols)
                    .Where(i => (vertical ? rows[i][line] : rows[line][i]) == '.').ToList();
                if (open.Count == 0) { Debug.LogWarning($"{room.id}: exit '{exit.side}' has no opening."); continue; }
                int first = open.Min(), last = open.Max();
                if (vertical)
                {
                    float x = exit.side == "right" ? Cols - .25f : .25f;
                    float top = Rows - first, bottom = Rows - 1 - last;
                    AddZone(parent, "Day Exit", ZoneKind.Exit, new Vector2(x, (top + bottom) * .5f) * T, new Vector2(.5f, top - bottom) * T);
                }
                else
                {
                    float y = exit.side == "top" ? Rows - .25f : .25f;
                    AddZone(parent, "Day Exit", ZoneKind.Exit, new Vector2((first + last + 1) * .5f, y) * T, new Vector2(last + 1 - first, .5f) * T);
                }
            }
        }

        static void AddBackground(Transform parent, string id, string source)
        {
            string file = Path.GetFileNameWithoutExtension(source ?? $"map-{id}");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Day3AssetPostprocessor.MapsRoot}{file}.png");
            if (sprite == null) { Debug.LogWarning($"{id}: background {file}.png is missing."); return; }
            var go = new GameObject("Background", typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite; // bottom-left pivot, 1280×720 px at 40 PPU = 32×18 units
            renderer.sortingOrder = -100;
        }

        // One set of per-kind tilemaps plus objects and hazards under a named child of the room.
        sealed class Group
        {
            readonly Transform parent;
            readonly string name;
            readonly TileSet tiles;
            readonly bool variable;
            readonly Dictionary<Kind, Tilemap> layers = new();
            readonly HashSet<Vector2Int> hazards = new();
            Tilemap hallucination;
            GameObject root;
            Transform objects;

            public Group(Transform parent, string name, TileSet tiles, bool variable)
            {
                this.parent = parent; this.name = name; this.tiles = tiles; this.variable = variable;
                if (!variable) EnsureRoot();
            }

            // Variable groups exist only when the room has a drunk stage.
            public GameObject Root => root;

            public Transform Objects
            {
                get
                {
                    EnsureRoot();
                    if (objects == null) { objects = new GameObject("Objects").transform; objects.SetParent(root.transform, false); }
                    return objects;
                }
            }

            void EnsureRoot()
            {
                if (root != null) return;
                root = new GameObject(name);
                root.transform.SetParent(parent, false);
            }

            public void SetTile(Kind kind, Vector2Int cell)
            {
                if (!layers.TryGetValue(kind, out Tilemap map)) layers[kind] = map = CreateLayer(kind);
                // Collision always uses the full-cell tile: a tile's transform also scales its collider shape.
                map.SetTile((Vector3Int)cell, tiles[kind]);

                // The painting leaves out the walls that come and go, so those get their own art layer.
                if (!variable || kind != Kind.Solid) return;
                if (hallucination == null)
                {
                    var go = new GameObject("Solid Art", typeof(Tilemap), typeof(TilemapRenderer));
                    go.transform.SetParent(map.transform, false);
                    go.GetComponent<TilemapRenderer>().sortingOrder = 1;
                    hallucination = go.GetComponent<Tilemap>();
                }
                hallucination.SetTile((Vector3Int)cell, tiles.Hallucination);
            }

            public void AddHazard(Vector2Int cell)
            {
                EnsureRoot();
                hazards.Add(cell);
            }

            // Broken glass: one LevelTrigger hazard per horizontal run, a little inside the cells.
            public void BuildHazards()
            {
                if (hazards.Count == 0) return;
                var holder = new GameObject("Broken Glass").transform;
                holder.SetParent(root.transform, false);
                foreach (var row in hazards.GroupBy(c => c.y))
                {
                    var xs = row.Select(c => c.x).OrderBy(x => x).ToList();
                    for (int i = 0; i < xs.Count;)
                    {
                        int start = xs[i], end = start;
                        while (i + 1 < xs.Count && xs[i + 1] == end + 1) { end++; i++; }
                        i++;
                        var glass = AddZone(holder, $"Glass ({start}-{end},{Rows - 1 - row.Key})", ZoneKind.Hazard,
                            new Vector2((start + end + 1) * .5f, row.Key + .5f) * T, new Vector2(end + 1 - start - .2f, .7f) * T);
                        var zone = new SerializedObject(glass.GetComponent<LevelTrigger>());
                        zone.FindProperty("hazard").enumValueIndex = (int)CharacterHazardKind.BrokenGlass;
                        zone.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            Tilemap CreateLayer(Kind kind)
            {
                EnsureRoot();
                var go = new GameObject(kind.ToString(), typeof(Tilemap), typeof(TilemapRenderer));
                go.transform.SetParent(root.transform, false);
                var renderer = go.GetComponent<TilemapRenderer>();
                renderer.sortingOrder = 0;
                renderer.enabled = false; // debug colours; enable to see the collision cells over the painting

                var collider = go.AddComponent<TilemapCollider2D>();
                switch (kind)
                {
                    // Solid keeps one box per tile: a merged CompositeCollider2D (Polygons) dropped one-tile
                    // pillars at 0.625-unit cells, depending on its offset distance. The capsule slides over seams.
                    case Kind.OneWay:
                        collider.usedByEffector = true;
                        var effector = go.AddComponent<PlatformEffector2D>();
                        effector.useOneWay = true;
                        effector.surfaceArc = 170f; // under 180: a body moving past a side is not stopped (web: landing only)
                        break;
                    case Kind.Conveyor:
                        var belt = new SerializedObject(go.AddComponent<PlatformSurface2D>());
                        belt.FindProperty("beltSpeed").floatValue = BeltSpeed; // '>' runs right
                        belt.ApplyModifiedPropertiesWithoutUndo();
                        break;
                    case Kind.Sofa:
                        go.AddComponent<Day3Bounce>();
                        break;
                }
                return go.GetComponent<Tilemap>();
            }
        }

        sealed class TileSet
        {
            readonly Dictionary<Kind, Tile> tiles = new();
            public Tile Hallucination { get; }

            public TileSet()
            {
                Sprite white = Placeholder.WhiteSprite();
                foreach (Kind kind in Enum.GetValues(typeof(Kind)))
                    tiles[kind] = MakeTile(kind.ToString(), white, DebugColors[kind], 1f, 0f, Tile.ColliderType.Grid);
                Hallucination = MakeTile("Hallucination Art", LoadSprite("Objects/hallu.png"), Color.white, 1f, 0f, Tile.ColliderType.None);
            }

            public Tile this[Kind kind] => tiles[kind];

            static Tile MakeTile(string name, Sprite sprite, Color color, float size, float lift, Tile.ColliderType collider)
            {
                Directory.CreateDirectory(TilesRoot);
                string path = $"{TilesRoot}{name}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile, path); }
                tile.sprite = sprite;
                tile.color = color;
                tile.colliderType = collider;
                Vector3 bounds = sprite.bounds.size;
                tile.transform = Matrix4x4.TRS(new Vector3(0f, lift * T, 0f), Quaternion.identity,
                    new Vector3(size * T / bounds.x, size * T / bounds.y, 1f));
                tile.flags = TileFlags.LockColor | TileFlags.LockTransform;
                EditorUtility.SetDirty(tile);
                return tile;
            }
        }

        // Object prefabs. Pivots sit on the bottom centre of their cell; sizes are the prototype's (px / 40 = tiles) times T.
        sealed class ObjectPrefabs
        {
            public const float CartWidth = 2f, GuardWidth = 1.1f, ChairWidth = 1f;
            public readonly GameObject Bottle, Cart, Guard, SwivelChair, CrumbleBox, Spawn;

            public ObjectPrefabs()
            {
                Directory.CreateDirectory(PrefabRoot);
                Bottle = Save("Bottle", root =>
                {
                    var trigger = root.AddComponent<BoxCollider2D>();
                    trigger.isTrigger = true;
                    trigger.size = new Vector2(.6f, .9f) * T;
                    trigger.offset = new Vector2(0f, .5f * T);
                    var bottle = new SerializedObject(root.AddComponent<Day3Bottle>());
                    bottle.FindProperty("visual").objectReferenceValue = Visual(root, "bottle.png", 26f, 0f);
                    bottle.ApplyModifiedPropertiesWithoutUndo();
                });
                // Two tiles wide, deck on the top of its cell, rolls right first; riders land from above only.
                Cart = Save("Cart", root =>
                {
                    root.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                    var deck = root.AddComponent<BoxCollider2D>();
                    deck.size = new Vector2(CartWidth, .4f) * T;
                    deck.offset = new Vector2(0f, .8f * T);
                    deck.usedByEffector = true;
                    root.AddComponent<PlatformEffector2D>().useOneWay = true;
                    Shuttle(root, Visual(root, "cart.png", 104f, .3f).transform, true);
                });
                Guard = Patrol("Guard", "guard.png", 120f, -.1f, new Vector2(GuardWidth, 110f / PixelsPerTile));
                SwivelChair = Patrol("Swivel Chair", "chair.png", 58f, -.1f, new Vector2(ChairWidth, 34f / PixelsPerTile));
                // StageOne's Carton setup with the Day 3 boxes art.
                CrumbleBox = Save("Crumble Box", root =>
                {
                    var box = root.AddComponent<BoxCollider2D>();
                    box.size = Vector2.one * T;
                    box.offset = new Vector2(0f, .5f * T);
                    var visual = Visual(root, "boxes.png", 44f, .55f); // centre pivot, 2 px raised
                    var cue = root.AddComponent<Day3SfxCue>();
                    var breakaway = root.AddComponent<StageBreakaway>();
                    var so = new SerializedObject(breakaway);
                    so.FindProperty("visual").objectReferenceValue = visual;
                    var surfaces = so.FindProperty("surfaces");
                    surfaces.arraySize = 1;
                    surfaces.GetArrayElementAtIndex(0).objectReferenceValue = box;
                    so.FindProperty("warningSeconds").floatValue = CrumbleDelay;
                    so.FindProperty("restoreSeconds").floatValue = CrumbleRespawn;
                    so.FindProperty("requireContinuousContact").boolValue = false;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    UnityEventTools.AddStringPersistentListener(GetEvent(breakaway, "onDropped"), cue.Play, "crumble");
                });
                Spawn = Save("Spawn", root =>
                {
                    var point = new GameObject("Point").transform;
                    point.SetParent(root.transform, false);
                    point.localPosition = new Vector3(0f, RunnerHalfHeight, 0f);
                    var marker = Visual(root, null, 0f, .5f);
                    marker.sprite = Placeholder.WhiteSprite();
                    marker.color = new Color(0f, 1f, 0f, .25f);
                    marker.transform.localScale = new Vector3(.4f, 1f, 1f);
                    marker.sortingOrder = 5;
                });
            }

            static GameObject Patrol(string name, string file, float widthPixels, float visualY, Vector2 size) => Save(name, root =>
            {
                root.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                var zone = new SerializedObject(root.AddComponent<LevelTrigger>()); // a moving hazard, like StageOne's chair
                zone.FindProperty("kind").enumValueIndex = (int)ZoneKind.Hazard;
                zone.ApplyModifiedPropertiesWithoutUndo();
                var box = root.GetComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = size * T;
                box.offset = new Vector2(0f, size.y * .5f * T);
                Shuttle(root, Visual(root, file, widthPixels, visualY).transform, false);
            });

            static void Shuttle(GameObject root, Transform visual, bool startRight)
            {
                var so = new SerializedObject(root.AddComponent<ShuttlePlatform2D>());
                so.FindProperty("visual").objectReferenceValue = visual;
                so.FindProperty("startRight").boolValue = startRight;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            static SpriteRenderer Visual(GameObject root, string file, float widthPixels, float y)
            {
                var visual = new GameObject("Visual", typeof(SpriteRenderer));
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = new Vector3(0f, y * T, 0f); // y in tiles
                var renderer = visual.GetComponent<SpriteRenderer>();
                renderer.sortingOrder = 10;
                if (file == null) return renderer;
                renderer.sprite = file == "bottle.png"
                    ? AssetDatabase.LoadAssetAtPath<Sprite>(NpcPrefabBuilder.BeerSpritePath)
                        ?? throw new FileNotFoundException("Import the shared Beer sprite first.", NpcPrefabBuilder.BeerSpritePath)
                    : LoadSprite("Objects/" + file);
                float scale = file == "bottle.png" ? T / renderer.sprite.bounds.size.y : Px(widthPixels) / renderer.sprite.bounds.size.x;
                visual.transform.localScale = new Vector3(scale, scale, 1f);
                return renderer;
            }

            static GameObject Save(string name, Action<GameObject> build)
            {
                var root = new GameObject(name);
                try
                {
                    build(root);
                    return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}{name}.prefab");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
        }

        static UnityEvent GetEvent(UnityEngine.Object owner, string field) =>
            (UnityEvent)owner.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(owner);

        static class Placeholder
        {
            const string WhitePath = Day3AssetPostprocessor.PlaceholderRoot + "white.png";

            // A plain 4×4 white square (1 unit at 4 PPU) for debug tiles and markers.
            public static Sprite WhiteSprite()
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhitePath);
                if (sprite != null) return sprite;
                Directory.CreateDirectory(Day3AssetPostprocessor.PlaceholderRoot);
                var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                texture.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
                File.WriteAllBytes(WhitePath, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(WhitePath, ImportAssetOptions.ForceSynchronousImport);
                return AssetDatabase.LoadAssetAtPath<Sprite>(WhitePath);
            }
        }

        static Sprite LoadSprite(string relative)
        {
            string path = ArtRoot + relative;
            return AssetDatabase.LoadAssetAtPath<Sprite>(path)
                ?? throw new FileNotFoundException("Import the Day 3 art first.", path);
        }

        static void BuildScene(List<RoomBuild> builds)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mapRoot = new GameObject("Day 3 Map").transform;
            SharedWorldInstaller.EnsureLevel(mapRoot.gameObject);
            var rooms = new List<Day3Room>();
            Transform start = null;
            string openingLabel = builds[0].label;
            foreach (RoomBuild build in builds)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(build.prefab, mapRoot);
                // Rooms are 20×11.25 units; the source's y grows downward, so it is flipped here.
                instance.transform.position = new Vector3(build.at.x * Day3Room.Size.x, -build.at.y * Day3Room.Size.y, 0f);
                rooms.Add(instance.GetComponent<Day3Room>());
                if (start == null) start = instance.transform.Find(build.spawnPath);
            }

            // Runner: the StageOne player, with LevelProgressController handling checkpoints, death and god mode.
            var runner = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RunnerPrefab));
            runner.transform.position = start.position;
            var motor = runner.GetComponent<PlatformerMotor>();

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = Day3Room.Size.y * .5f; // 5.625, as in StageOne
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            Vector3 firstRoom = rooms[0].transform.position;
            cameraObject.transform.position = firstRoom + (Vector3)(Day3Room.Size * .5f) + new Vector3(0f, 0f, -10f);
            var roomCamera = cameraObject.AddComponent<RoomCameraController>();
            roomCamera.Configure(runner.transform, rooms.Select(room => new RoomCameraController.RoomFrame(room.id,
                room.transform, new Rect(Vector2.zero, Day3Room.Size), room.at)).ToArray());

            BuildSfx(motor);
            var (objective, banner) = BuildHud(openingLabel);

            var progress = runner.AddComponent<LevelProgressController>();
            var so = new SerializedObject(progress);
            so.FindProperty("start").objectReferenceValue = start;
            so.FindProperty("fallLimit").floatValue = -2f;
            so.FindProperty("objective").objectReferenceValue = objective;
            so.FindProperty("openingObjective").stringValue = openingLabel;
            so.FindProperty("completionBanner").objectReferenceValue = banner;
            so.FindProperty("levelCamera").objectReferenceValue = roomCamera;
            so.ApplyModifiedPropertiesWithoutUndo();

            // A death puts the moving and breaking things back, like the prototype reloading the room.
            UnityEvent onRespawn = GetEvent(progress, "onRespawn");
            foreach (Day3Room room in rooms)
            {
                foreach (var breakaway in room.GetComponentsInChildren<StageBreakaway>(true))
                    UnityEventTools.AddPersistentListener(onRespawn, breakaway.ResetObstacle);
                foreach (var shuttle in room.GetComponentsInChildren<ShuttlePlatform2D>(true))
                    UnityEventTools.AddPersistentListener(onRespawn, shuttle.ResetShuttle);
                foreach (var bottle in room.GetComponentsInChildren<Day3Bottle>(true))
                    UnityEventTools.AddPersistentListener(onRespawn, bottle.ResetBottle);
            }

            var music = new GameObject("Music");
            AddMusic(music.transform, "bgm-sober", .6f);
            AddMusic(music.transform, "bgm-drunk", 0f);
            SharedWorldInstaller.AddStatusHud(scene);
            LevelMusicInstaller.EnsureScene(scene);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // One cue per event; the files are named "<event>-<n>".
        static Day3Sfx BuildSfx(PlatformerMotor motor)
        {
            var go = new GameObject("Sound Effects", typeof(AudioSource));
            go.GetComponent<AudioSource>().playOnAwake = false;
            var sfx = go.AddComponent<Day3Sfx>();
            var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxRoot.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
                .GroupBy(clip => clip.name.Substring(0, clip.name.LastIndexOf('-')))
                .OrderBy(group => group.Key)
                .ToList();
            var so = new SerializedObject(sfx);
            so.FindProperty("runner").objectReferenceValue = motor;
            var cues = so.FindProperty("cues");
            cues.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++)
            {
                var cue = cues.GetArrayElementAtIndex(i);
                cue.FindPropertyRelative("name").stringValue = clips[i].Key;
                cue.FindPropertyRelative("volume").floatValue = 1f;
                var list = cue.FindPropertyRelative("clips");
                var ordered = clips[i].OrderBy(c => c.name).ToList();
                list.arraySize = ordered.Count;
                for (int j = 0; j < ordered.Count; j++) list.GetArrayElementAtIndex(j).objectReferenceValue = ordered[j];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return sfx;
        }

        // StageOne-style HUD: room number top-left, controls bottom-left, a completion banner.
        static (Text objective, GameObject banner) BuildHud(string openingLabel)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            var hud = new GameObject("Stage HUD", typeof(Canvas), typeof(CanvasScaler));
            hud.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            var objective = Label(hud.transform, "Room", font, openingLabel, 56, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(40, -30), new Vector2(400, 80));
            Label(hud.transform, "Controls", font, "A / D 移動　Space 跳（空中可再跳一次）　R 重來　G 飛行", 28,
                TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(40, 30), new Vector2(1400, 50));

            var banner = new GameObject("Completion Banner", typeof(RectTransform), typeof(Image));
            banner.transform.SetParent(hud.transform, false);
            var rect = (RectTransform)banner.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            banner.GetComponent<Image>().color = new Color(0f, 0f, 0f, .65f);
            Label(banner.transform, "Day Clear", font, "下班了", 120, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), new Vector2(0, 60), new Vector2(1200, 160));
            Label(banner.transform, "Restart Hint", font, "R 重新開始", 40, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), new Vector2(0, -60), new Vector2(1200, 60));
            banner.SetActive(false);
            return (objective, banner);
        }

        static Text Label(Transform parent, string name, Font font, string text, int size, TextAnchor anchor,
            Vector2 anchorPoint, Vector2 position, Vector2 dimensions)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchorPoint;
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            var label = go.GetComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.alignment = anchor;
            label.color = Color.white;
            label.text = text;
            label.raycastTarget = false;
            go.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, .8f);
            return label;
        }

        static void AddMusic(Transform parent, string clipName, float volume)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{MusicRoot}{clipName}.mp3");
            var go = new GameObject(clipName, typeof(AudioSource));
            go.transform.SetParent(parent, false);
            var source = go.GetComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = true;
            source.volume = volume;
        }
    }
}
