using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OverMyDeadBody.Editor
{
    // Factory art is parented to the existing tiles and mechanisms so it follows their state.
    internal sealed class Day4RoomArt
    {
        private const string Import = "Assets/Import/D4";
        private const string Props = Import + "/物件";
        private const float PixelsPerUnit = 64f;
        private readonly Material material;
        private readonly int number;

        internal Day4RoomArt(Material material, int number)
        {
            this.material = material;
            this.number = number;
        }

        internal void Apply(Day3Room room)
        {
            foreach (Transform child in room.transform.Cast<Transform>().ToArray())
                if (child.name is "Grid" or "Backdrop" or "Existing Room Artwork")
                    UnityEngine.Object.DestroyImmediate(child.gameObject);

            Transform art = NewChild(room.transform, "Imported Room Art");
            var id = $"3-{number}";
            var background = ReadSprite($"{Import}/背景/{id}.jpg");
            Draw(art, "Background", background, Day3Room.Size * 0.5f, Day3Room.Size, -100);

            foreach (Sprite sprite in AssetDatabase.LoadAllAssetsAtPath($"{Import}/前景/{id}.png").OfType<Sprite>()
                         .OrderBy(sprite => sprite.name, StringComparer.Ordinal))
            {
                Vector2 center = sprite.rect.center / PixelsPerUnit;
                // The workshop entrance painting is three pixels narrower than the room.
                if (number == 11 && sprite.name == "Factory_EntrancePlatform")
                    center.y -= 40f / PixelsPerUnit;
                Draw(art, sprite.name, sprite, center, sprite.rect.size / PixelsPerUnit, -20);
            }

            foreach (var tile in room.GetComponentsInChildren<BoxCollider2D>(true))
                DecorateTile(tile, room.staticLayers.transform);

            foreach (Day3Faller sign in room.GetComponentsInChildren<Day3Faller>(true))
            {
                var renderer = sign.GetComponent<SpriteRenderer>();
                renderer.sprite = Prop("掉落警示牌_80x60");
                renderer.color = Color.white;
                renderer.size = renderer.sprite.rect.size / PixelsPerUnit;
            }

            BindSensorIndicators(room);
            if (number == 11)
                NpcPrefabBuilder.PopulateFactoryEntrance(room.transform);
        }

        private void DecorateTile(BoxCollider2D box, Transform staticLayer)
        {
            Transform tile = box.transform;
            Transform placeholder = tile.Find("Surface");
            if (placeholder != null)
                placeholder.GetComponent<SpriteRenderer>().enabled = false;

            if (tile.name.StartsWith("# ", StringComparison.Ordinal))
            {
                if (!tile.IsChildOf(staticLayer))
                    DrawTop(box, Prop("地形變化平台_120x40"), Day3Room.TileSize);
                else
                    FillMissingTerrain(box);
            }
            else if (tile.name.StartsWith("= ", StringComparison.Ordinal))
                DrawTop(box, Prop("地形變化平台_藍色_80x40"), 0.35f);
            else if (tile.TryGetComponent(out Day3Bounce sofa))
                Bind(BuildLoop(DrawTop(box, Prop("彈跳沙發_80x40"), Day3Room.TileSize), "彈跳沙發", false), sofa, "animationFrames");
            else if (tile.TryGetComponent<PlatformSurface2D>(out _) && tile.name[0] is '<' or '>')
            {
                int width = ClosestWidth(box.size.x, 80, 160, 320);
                var belt = DrawTop(box, Prop($"輸送帶_{width}x40"), Day3Room.TileSize);
                belt.flipX = tile.name[0] == '<';
                tile.Find("Belt")?.gameObject.SetActive(false);
                BuildLoop(belt, $"輸送帶/Conveyor_{width}x40");
            }
            else if (tile.TryGetComponent<SlickSurface2D>(out _))
                DrawSpill(box, !tile.IsChildOf(staticLayer));
            else if (tile.name.StartsWith("Glass ^ ", StringComparison.Ordinal))
                DrawWaste(box);
            else if (tile.name.StartsWith("g ", StringComparison.Ordinal))
            {
                int width = ClosestWidth(box.size.x, 80, 120, 440, 480, 560);
                DrawTop(box, Prop($"感應平台_{width}x40"), Day3Room.TileSize);
            }
            else if (tile.name.StartsWith("G ", StringComparison.Ordinal))
            {
                string gate = box.size.x > Day3Room.TileSize ? "感應閘門_80x40" : "感應閘門_40x80";
                Draw(tile, "Circuit gate", Prop(gate), box.offset, box.size, 1);
            }
            else if (tile.TryGetComponent<Day3Shutter>(out var shutter))
            {
                var settings = new SerializedObject(shutter);
                var steel = (SpriteRenderer)settings.FindProperty("steel").objectReferenceValue;
                steel.sprite = ReadSprite($"{Props}/鐵捲門_40x100.png", "Factory_ShutterSlats");
                steel.color = Color.white;
                steel.drawMode = SpriteDrawMode.Tiled;
                DrawTop(box, Prop("鐵捲門_40x100"), Day3Room.TileSize);
            }
            else if (tile.TryGetComponent<Day3Patrol>(out _))
            {
                // Factory patrols use the robot artwork, including instances based on the guard prefab.
                var trigger = tile.GetComponent<LevelTrigger>();
                var hazard = new SerializedObject(trigger);
                hazard.FindProperty("showHazardOutline").boolValue = true;
                hazard.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);
                var visual = tile.Find("Visual").GetComponent<SpriteRenderer>();
                if (visual.TryGetComponent<Animator>(out var guardWalk))
                {
                    guardWalk.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(guardWalk);
                }
                CenterProp(visual, Prop("工廠機器人_輪式_60x80"));
                BuildLoop(visual, "機器人/Robot_Wheeled_60x80");
                // The patrol root is at floor level. Rest the bottom row of the sprite on that origin.
                Vector3 position = visual.transform.localPosition;
                position.y = -visual.sprite.bounds.min.y * visual.transform.localScale.y;
                visual.transform.localPosition = position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual.transform);
            }
            else if (tile.TryGetComponent<ShuttlePlatform2D>(out _) && tile.name.StartsWith("Cart ", StringComparison.Ordinal))
                CenterProp(tile.Find("Visual").GetComponent<SpriteRenderer>(), Prop(number == 20 ? "升降梯_80x40" : "自動化運輸車_80x30"));
            else if (tile.TryGetComponent<StageBreakaway>(out var boxBehaviour))
            {
                CenterProp(tile.Find("Visual").GetComponent<SpriteRenderer>(), Prop("紙箱_40x40"));
                var settings = new SerializedObject(boxBehaviour);
                settings.FindProperty("breakFrames").arraySize = 0;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private void FillMissingTerrain(BoxCollider2D box)
        {
            // The tested route changed after the positioning artwork was drawn. Paint the
            // revised footholds at their real contact heights, using the existing colliders.
            string tile = box.name;
            bool missing = number switch
            {
                11 => tile == "# (1,7)",
                12 => tile is "# (7,10)" or "# (14,10)",
                17 => tile == "# (15,16)",
                19 => tile == "# (14,4)" || tile == "# (0,6)",
                _ => false
            };
            if (missing)
                DrawTop(box, Prop("地形變化平台_160x40"), Day3Room.TileSize);
        }

        private void BindSensorIndicators(Day3Room room)
        {
            if (!room.TryGetComponent(out Day3Circuit circuit))
                return;

            var settings = new SerializedObject(circuit);
            SerializedProperty sensors = settings.FindProperty("sensors");
            for (int index = 0; index < sensors.arraySize; index++)
            {
                var sensor = sensors.GetArrayElementAtIndex(index);
                var field = (BoxCollider2D)sensor.FindPropertyRelative("field").objectReferenceValue;
                Transform placeholder = field.transform.Find("Sensor Field");
                placeholder.GetComponent<SpriteRenderer>().enabled = false;
                // Keep the actual trigger dimensions and show the switch at the edge of the floor.
                var renderer = Draw(field.transform, "Factory switch", Prop("感應開關_40x50"),
                    field.offset + Vector2.up * 0.1f, new Vector2(0.625f, 0.78f), 3);
                sensor.FindPropertyRelative("indicator").objectReferenceValue =
                    BuildLoop(renderer, "感應開關/Switch_40x50", false);
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private void DrawWaste(BoxCollider2D box)
        {
            box.transform.Find("Existing Glass").GetComponent<SpriteRenderer>().enabled = false;
            float width = box.size.x + 2 * Day3ReferenceBuilder.GlassInset;
            int pixels = ClosestWidth(width, 80, 120, 160, 200, 360, 440, 640, 960);
            Draw(box.transform, "Factory waste", Prop($"工廠廢棄物_{pixels}x40"),
                box.offset + Vector2.up * (box.size.y * 0.5f - 0.12f), new Vector2(width, 0.57f), 3);
        }

        private void DrawSpill(BoxCollider2D box, bool changesWithWorld)
        {
            float width = box.size.x;
            // These solid stretches extend into the gaps left by the fixed foreground painting.
            if (number == 11 && changesWithWorld)
                DrawTop(box, Prop("地形變化平台_120x40"), Day3Room.TileSize);
            else if (number == 16 && box.name == "~ (6,12)")
            {
                float extension = 3 * Day3Room.TileSize;
                Vector2 center = box.offset + Vector2.right * ((width - extension) * 0.5f);
                Draw(box.transform, "Factory surface", Prop("地形變化平台_120x40"), center,
                    new Vector2(extension, Day3Room.TileSize), 1);
            }

            int pixels = ClosestWidth(width, 40, 80, 120, 160, 200, 240, 320, 480);
            var sprite = Prop($"嘔吐物_{pixels}x20");
            var visual = Draw(box.transform, "Factory spill", sprite,
                box.offset + Vector2.up * (box.size.y * 0.5f - sprite.rect.height / (2 * PixelsPerUnit)),
                new Vector2(width, sprite.rect.height / PixelsPerUnit), 2);
            BuildLoop(visual, $"嘔吐物/Vomit_Drip_{pixels}x20");
        }

        private SpriteRenderer DrawTop(BoxCollider2D box, Sprite sprite, float height) =>
            Draw(box.transform, "Factory surface", sprite,
                box.offset + Vector2.up * (box.size.y - height) * 0.5f, new Vector2(box.size.x, height), 1);

        private SpriteRenderer Draw(Transform parent, string name, Sprite sprite, Vector2 center, Vector2 size, int order)
        {
            var renderer = NewChild(parent, name).gameObject.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.sprite = sprite;
            Vector2 scale = size / sprite.bounds.size;
            renderer.transform.localPosition = center - (Vector2)sprite.bounds.center * scale;
            renderer.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            return renderer;
        }

        private static void CenterProp(SpriteRenderer renderer, Sprite sprite)
        {
            renderer.sprite = sprite;
            renderer.drawMode = SpriteDrawMode.Simple;
            renderer.color = Color.white;
            renderer.transform.localScale = Vector3.one * (sprite.pixelsPerUnit / PixelsPerUnit);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.transform);
        }

        private static StageSpriteLoop BuildLoop(SpriteRenderer renderer, string folder, bool playOnEnable = true)
        {
            Sprite[] frames = Directory.GetFiles($"{Props}/{folder}", "frame_*.png")
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => ReadSprite(path.Replace('\\', '/'), "Factory_Frame")).ToArray();
            if (frames.Length == 0)
                throw new InvalidDataException($"No animation frames in {folder}.");

            renderer.sprite = frames[0];
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            var loop = renderer.gameObject.AddComponent<StageSpriteLoop>();
            var settings = new SerializedObject(loop);
            settings.FindProperty("playOnEnable").boolValue = playOnEnable;
            SerializedProperty frameList = settings.FindProperty("frames");
            frameList.arraySize = frames.Length;
            for (int index = 0; index < frames.Length; index++)
                frameList.GetArrayElementAtIndex(index).objectReferenceValue = frames[index];
            settings.ApplyModifiedPropertiesWithoutUndo();
            return loop;
        }

        private static void Bind(UnityEngine.Object value, Component owner, string property)
        {
            var settings = new SerializedObject(owner);
            settings.FindProperty(property).objectReferenceValue = value;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static int ClosestWidth(float width, params int[] sizes) =>
            sizes.OrderBy(size => Mathf.Abs(size - width * PixelsPerUnit)).First();

        private static Sprite Prop(string name) => ReadSprite($"{Props}/{name}.png", name + "_0");

        private static Sprite ReadSprite(string path, string name = null)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            return sprites.FirstOrDefault(sprite => sprite.name == name)
                ?? (sprites.Length == 1 ? sprites[0] : throw new InvalidDataException($"Missing sprite {name} at {path}."));
        }

        private static Transform NewChild(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
