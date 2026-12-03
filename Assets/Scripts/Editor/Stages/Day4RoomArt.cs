using System;
using System.IO;
using System.Linq;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;

namespace OverMyDeadBody.Editor
{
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
            Draw(art, "Background", ReadSprite($"{Import}/背景/{id}.jpg"), Day3Room.Size * 0.5f, Day3Room.Size, -100);

            foreach (Sprite sprite in AssetDatabase.LoadAllAssetsAtPath($"{Import}/前景/{id}.png").OfType<Sprite>()
                         .OrderBy(sprite => sprite.name, StringComparer.Ordinal))
            {
                Vector2 center = sprite.rect.center;
                Vector2 size = sprite.rect.size;
                if (number == 11 && sprite.name == "Factory_Foreground_Right")
                {
                    // The source stops three pixels before the right room boundary.
                    center.x += 1.5f;
                    size.x += 3f;
                }
                // The low passages can hide the edge of the Runner's sprite on contact.
                int order = number is 17 or 18 && (sprite.name is "Factory_Foreground_Left" or "Factory_Foreground_Right") ? 16 : -20;
                Draw(art, sprite.name, sprite, center / PixelsPerUnit, size / PixelsPerUnit, order);
            }

            foreach (var state in room.GetComponentsInChildren<WorldStageObject>(true))
                Configure(state, "showOutline", false);

            foreach (var tile in room.GetComponentsInChildren<BoxCollider2D>(true))
                DecorateTile(tile, room);
            ConfigureDeathReactions(room);

            if (number == 17)
                AlignRoom17Waste(room);

            foreach (Day3Faller sign in room.GetComponentsInChildren<Day3Faller>(true))
            {
                sign.transform.localPosition += Vector3.left * (Day3Room.TileSize * 0.5f);
                var renderer = sign.GetComponent<SpriteRenderer>();
                renderer.sprite = Prop("掉落警示牌_80x60");
                renderer.color = Color.white;
                renderer.size = renderer.sprite.rect.size / PixelsPerUnit;
                if (number == 18)
                {
                    // The top 20 pixels are chains attached to the ceiling, above the metal panel.
                    sign.transform.localPosition += Vector3.down * (10f / PixelsPerUnit);
                    var hitbox = sign.GetComponent<BoxCollider2D>();
                    hitbox.size = new Vector2(renderer.size.x, 40f / PixelsPerUnit);
                    hitbox.offset = Vector2.down * (10f / PixelsPerUnit);
                    Configure(sign, "stopOnTerrain", true);
                }
            }

            BindCircuitArt(room, art);
            if (number == 11)
                NpcPrefabBuilder.PopulateFactoryEntrance(room.transform);
        }

        internal static void ConfigureDeathReactions(Day3Room room)
        {
            // Factory decoration replaces these glass tiles with waste or gears.
            foreach (var danger in room.GetComponentsInChildren<Day3Danger>(true))
                if (danger.name.StartsWith("Glass ^ ", StringComparison.Ordinal))
                    Day3RoomArt.SetHazardReaction(danger, CharacterHazardKind.Generic);
        }

        private void DecorateTile(BoxCollider2D box, Day3Room room)
        {
            Transform tile = box.transform;
            Transform placeholder = tile.Find("Surface");
            if (placeholder != null)
                placeholder.GetComponent<SpriteRenderer>().enabled = false;

            bool variant = !tile.IsChildOf(room.staticLayers.transform);
            int width = Mathf.RoundToInt(box.size.x * PixelsPerUnit);
            if (tile.name.StartsWith("# ", StringComparison.Ordinal) && variant)
            {
                DrawTop(box, Prop($"地形變化平台_{width}x40"), Day3Room.TileSize);
                if (number == 12 && tile.name == "# (7,10)")
                {
                    DrawSharedWaste(room, tile, "160x40", 440, 400);
                    DrawSharedWaste(room, tile, "80x40", 840, 400);
                }
            }
            else if (number == 19 && tile.name == "= (1,6)")
                DrawPixels(room, tile, "Sober foothold", Prop("地形變化平台_藍色_80x40"), 40, 240);
            else if (tile.TryGetComponent(out Day3Bounce sofa))
                Configure(sofa, "animationFrames",
                    BuildLoop(DrawTop(box, Prop("彈跳沙發_80x40"), Day3Room.TileSize), "彈跳沙發", false));
            else if (tile.TryGetComponent<PlatformSurface2D>(out _) && tile.name[0] is '<' or '>')
            {
                var belt = DrawTop(box, Prop($"輸送帶_{width}x40"), Day3Room.TileSize);
                belt.flipX = tile.name[0] == '<';
                tile.Find("Belt")?.gameObject.SetActive(false);
                BuildLoop(belt, $"輸送帶/Conveyor_{width}x40");
            }
            else if (tile.TryGetComponent<SlickSurface2D>(out _))
                DrawSpill(box, room, width);
            else if (tile.name.StartsWith("Glass ^ ", StringComparison.Ordinal))
                DrawWaste(box, room, width);
            else if (tile.name.StartsWith("g ", StringComparison.Ordinal))
                DrawTop(box, Prop($"感應平台_{width}x40"), Day3Room.TileSize);
            else if (tile.TryGetComponent<Day3Shutter>(out var shutter))
                BindShutter(shutter);
            else if (tile.TryGetComponent<Day3Patrol>(out _))
                BindPatrol(tile);
            else if (tile.TryGetComponent<ShuttlePlatform2D>(out _))
            {
                bool lift = tile.name.StartsWith("Lift ", StringComparison.Ordinal);
                var renderer = tile.Find("Visual").GetComponent<SpriteRenderer>();
                CenterProp(renderer, Prop(lift ? "升降梯_80x40" : "自動化運輸車_80x30"));
                renderer.transform.localPosition = box.offset + Vector2.up *
                    ((box.size.y - renderer.sprite.rect.height / PixelsPerUnit) * 0.5f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.transform);
            }
            else if (tile.TryGetComponent<StageBreakaway>(out var boxBehaviour))
            {
                CenterProp(tile.Find("Visual").GetComponent<SpriteRenderer>(), Prop("紙箱_40x40"));
                var settings = new SerializedObject(boxBehaviour);
                settings.FindProperty("breakFrames").arraySize = 0;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private void BindShutter(Day3Shutter shutter)
        {
            var settings = new SerializedObject(shutter);
            int height = Mathf.RoundToInt(settings.FindProperty("reach").floatValue * PixelsPerUnit) + 20;
            string folder = $"鐵捲門/Rolling_Shutter_40x{height}";
            Sprite rest = ReadSprite($"{Props}/{folder}/retracted_green.png");
            var visual = NewChild(shutter.transform, "Rolling shutter frames").gameObject.AddComponent<SpriteRenderer>();
            visual.sharedMaterial = material;
            visual.sortingOrder = 6;
            visual.sprite = rest;
            visual.transform.localScale = Vector3.one * (rest.pixelsPerUnit / PixelsPerUnit);
            visual.transform.localPosition = (rest.rect.position + rest.pivot -
                new Vector2(rest.texture.width * 0.5f, rest.texture.height)) / PixelsPerUnit;

            shutter.transform.Find("Lip").gameObject.SetActive(false);
            ((SpriteRenderer)settings.FindProperty("steel").objectReferenceValue).enabled = false;
            ((SpriteRenderer)settings.FindProperty("warnLight").objectReferenceValue).enabled = false;
            settings.FindProperty("frameVisual").objectReferenceValue = visual;
            settings.FindProperty("restFrame").objectReferenceValue = rest;
            SetFrames(settings, "extensionFrames", ReadFrames(folder + "/Extend_8f"));
            SetFrames(settings, "closedFrames", ReadFrames(folder + "/Extended_Red_Blink_8f"));
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private void BindPatrol(Transform tile)
        {
            var visual = tile.Find("Visual").GetComponent<SpriteRenderer>();
            if (visual.TryGetComponent<Animator>(out var oldAnimator))
            {
                oldAnimator.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(oldAnimator);
            }

            (string sprite, string frames) = number switch
            {
                14 => ("工廠機器人_40x80", "機器人/Robot_40x80"),
                17 => ("轉椅_64x64", "轉椅"),
                20 => ("工廠機器人_機械手臂_120x120", "機器人/Robot_Arm_120x120"),
                _ => ("工廠機器人_輪式_60x80", "機器人/Robot_Wheeled_60x80")
            };
            CenterProp(visual, Prop(sprite));
            BuildLoop(visual, frames);
            if (number == 18)
            {
                var patrol = new SerializedObject(tile.GetComponent<Day3Patrol>());
                patrol.FindProperty("wallProbeHalfWidth").floatValue = visual.sprite.rect.width / (2f * PixelsPerUnit);
                patrol.ApplyModifiedPropertiesWithoutUndo();
            }
            Vector3 position = visual.transform.localPosition;
            position.y = -visual.sprite.bounds.min.y * visual.transform.localScale.y;
            visual.transform.localPosition = position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(visual.transform);
        }

        private void BindCircuitArt(Day3Room room, Transform art)
        {
            if (!room.TryGetComponent(out Day3Circuit circuit))
                return;

            var settings = new SerializedObject(circuit);
            SerializedProperty sensors = settings.FindProperty("sensors");
            for (int index = 0; index < sensors.arraySize; index++)
            {
                var sensor = sensors.GetArrayElementAtIndex(index);
                var field = (BoxCollider2D)sensor.FindPropertyRelative("field").objectReferenceValue;
                field.transform.Find("Sensor Field").GetComponent<SpriteRenderer>().enabled = false;

                // Several adjacent trigger cells can share the one switch shown in the positioning art.
                (string size, int x, int y) = (number, field.name) switch
                {
                    (13, "Sensor H (23,12)") => ("80x80", 920, 480),
                    (14, "Sensor H (19,15)") => ("40x50", 760, 590),
                    (15, "Sensor H (5,13)") => ("80x40", 200, 520),
                    (16, "Sensor H (22,10)") => ("80x80", 880, 400),
                    (17, "Sensor H (14,9)") => ("40x50", 560, 350),
                    (18, "Sensor H (29,3)") => ("40x50", 1160, 110),
                    (18, "Sensor H (9,15)") => ("40x50", 360, 590),
                    (20, "Sensor H (14,9)") => ("80x80", 560, 400),
                    _ => (null, 0, 0)
                };
                if (size == null) continue;
                var renderer = DrawPixels(room, field.transform, "Factory switch", Prop($"感應開關_{size}"), x, y);
                sensor.FindPropertyRelative("indicator").objectReferenceValue =
                    BuildLoop(renderer, $"感應開關/Switch_{size}", framesPerSecond: 4f);
                sensor.FindPropertyRelative("litFrame").intValue = 2;
            }

            SerializedProperty gates = settings.FindProperty("gates");
            for (int index = 0; index < gates.arraySize; index++)
            {
                var gate = gates.GetArrayElementAtIndex(index);
                var content = (GameObject)gate.FindPropertyRelative("content").objectReferenceValue;
                (string folder, int x, int y) = (number, content.name) switch
                {
                    (13, "G (28,12)") => ("Gate_Down_40x160", 1120, 480),
                    (15, "G (1,10)") => ("Gate_Horizontal_80x40", 40, 400),
                    (16, "G (6,1)") => ("Gate_Down_40x120", 240, 40),
                    (18, "G (1,4)") => ("Gate_Horizontal_80x40", 40, 160),
                    (18, "G (30,9)") => ("Gate_Down_40x80", 1200, 360),
                    (20, "G (3,3)") => ("Gate_Vertical_40x80", 120, 120),
                    _ => (null, 0, 0)
                };
                if (folder == null) continue;
                Sprite[] frames = ReadFrames($"閘門/{folder}");
                var renderer = DrawPixels(room, art, "Circuit gate", frames[0], x, y);
                var visual = renderer.gameObject.AddComponent<Day3GateVisual>();
                var animation = new SerializedObject(visual);
                SetFrames(animation, "loweringFrames", frames);
                animation.FindProperty("alignToSourceCanvas").boolValue = true;
                if (number == 18)
                    animation.FindProperty("gateCollider").objectReferenceValue = content;
                animation.ApplyModifiedPropertiesWithoutUndo();
                gate.FindPropertyRelative("visual").objectReferenceValue = visual;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private void DrawWaste(BoxCollider2D box, Day3Room room, int width)
        {
            box.transform.Find("Existing Glass").GetComponent<SpriteRenderer>().enabled = false;
            int pixels = width + Mathf.RoundToInt(Day3ReferenceBuilder.GlassInset * 2f * PixelsPerUnit);
            if (number == 11 && box.name != "Glass ^ (28,16)")
            {
                if (box.name == "Glass ^ (10,16)")
                    DrawPixels(room, box.transform, "Factory waste", Prop("工廠廢棄物_640x40"), 280, 640);
                else if (box.transform.parent != room.staticLayers.transform)
                    Configure(box.GetComponent<Day3Danger>(), "showOutline", false);
                return;
            }
            if (number == 12)
            {
                if (box.name == "Glass ^ (7,10)")
                    DrawPixels(room, box.transform, "Factory waste", Prop("工廠廢棄物_640x40"), 280, 400);
                else if (box.transform.parent != room.staticLayers.transform)
                    Configure(box.GetComponent<Day3Danger>(), "showOutline", false);
                return;
            }
            if (number is 13 or 15)
            {
                string size = pixels == 200 ? "200x80" : "80x40";
                Sprite gear = Prop($"工廠齒輪_{size}");
                var renderer = Draw(box.transform, "Factory gear", gear,
                    box.offset + Vector2.up * (gear.rect.height / PixelsPerUnit - box.size.y) * 0.5f,
                    gear.rect.size / PixelsPerUnit, 3);
                BuildLoop(renderer, $"齒輪/Gear_{size}");
                return;
            }

            int sourceWidth = ClosestWidth(pixels, 80, 120, 160, 200, 360, 440, 640, 960);
            Sprite waste = Prop($"工廠廢棄物_{sourceWidth}x40");
            Draw(box.transform, "Factory waste", waste, box.offset + Vector2.up * (Day3Room.TileSize - box.size.y) * 0.5f,
                new Vector2(pixels / PixelsPerUnit, Day3Room.TileSize), 3);
        }

        internal static void AlignRoom17Waste(Day3Room room)
        {
            var shared = room.staticLayers.transform.Find("Glass ^ (21,16)");
            var left = room.drunkLayers.transform.Find("Drunk ^ (17,16)/Content/Glass ^ (17,16)");
            var right = room.soberLayers.transform.Find("Sober ^ (22,16)/Content/Glass ^ (22,16)");
            Sprite pile = Prop("工廠廢棄物_200x40");
            PositionPile(left, 680);
            PositionPile(right, 840);

            // The central danger cell stays exposed while both platforms are raised.
            var roomArt = room.transform.Find("Imported Room Art");
            if (shared.Find("Factory waste") is Transform standalone)
                UnityEngine.Object.DestroyImmediate(standalone.gameObject);
            var centralWaste = roomArt.Find("Central waste") ?? NewChild(roomArt, "Central waste");
            var centralSprite = Prop("工廠廢棄物_80x40");
            if (!centralWaste.TryGetComponent(out SpriteRenderer centralRenderer))
                centralRenderer = centralWaste.gameObject.AddComponent<SpriteRenderer>();
            centralRenderer.sharedMaterial = left.Find("Factory waste").GetComponent<SpriteRenderer>().sharedMaterial;
            PlaceSprite(centralRenderer, centralSprite, new Vector2(860f, 50f) / PixelsPerUnit,
                new Vector2(40f, 20f) / PixelsPerUnit);
            centralRenderer.sortingOrder = 2;
            BindWasteOutline(shared.GetComponent<Day3Danger>(), centralRenderer);

            void PositionPile(Transform tile, int x)
            {
                var renderer = tile.Find("Factory waste").GetComponent<SpriteRenderer>();
                Vector2 size = pile.rect.size;
                Vector2 center = (new Vector2(x, 40f) + size * 0.5f) / PixelsPerUnit;
                Vector2 localCenter = tile.InverseTransformPoint(room.transform.TransformPoint(center));
                PlaceSprite(renderer, pile, localCenter, size / PixelsPerUnit);
            }
        }

        private void DrawSpill(BoxCollider2D box, Day3Room room, int width)
        {
            if (number == 11 && (box.name is "~ (10,16)" or "~ (18,16)"))
            {
                DrawTop(box, Prop("地形變化平台_120x40"), Day3Room.TileSize);
                if (box.name == "~ (10,16)")
                {
                    DrawSharedWaste(room, box.transform, "120x40", 280, 640);
                    DrawSharedWaste(room, box.transform, "200x40", 520, 640);
                    DrawSharedWaste(room, box.transform, "80x40", 840, 640);
                }
            }

            int pixels = ClosestWidth(width, 40, 80, 120, 160, 200, 240, 320, 480);
            var sprite = Prop($"嘔吐物_{pixels}x20");
            var visual = Draw(box.transform, "Factory spill", sprite,
                box.offset + Vector2.up * (box.size.y * 0.5f - sprite.rect.height / (2 * PixelsPerUnit)),
                new Vector2(box.size.x, sprite.rect.height / PixelsPerUnit), 4);
            BuildLoop(visual, $"嘔吐物/Vomit_Drip_{pixels}x20");
        }

        private void DrawSharedWaste(Day3Room room, Transform parent, string size, int x, int y)
        {
            var sprite = Prop($"工廠廢棄物_{size}");
            var visual = DrawPixels(room, parent, "Factory waste", sprite, x, y);
            var hazard = room.staticLayers.transform.Find($"Glass ^ ({x / 40},{y / 40})");
            if (hazard != null)
                BindWasteOutline(hazard.GetComponent<Day3Danger>(), visual);
        }

        private static void BindWasteOutline(Day3Danger hazard, SpriteRenderer visual)
        {
            Configure(hazard, "showOutline", true);
            Configure(hazard, "outlineVisual", visual);
        }

        private SpriteRenderer DrawTop(BoxCollider2D box, Sprite sprite, float height) =>
            Draw(box.transform, "Factory surface", sprite,
                box.offset + Vector2.up * (box.size.y - height) * 0.5f, new Vector2(box.size.x, height), 1);

        private SpriteRenderer DrawPixels(Day3Room room, Transform parent, string name, Sprite sprite, int x, int y)
        {
            Vector2 center = new Vector2(x + sprite.rect.width / 2f, 720 - y - sprite.rect.height / 2f) / PixelsPerUnit;
            Vector2 localCenter = parent.InverseTransformPoint(room.transform.TransformPoint(center));
            return Draw(parent, name, sprite, localCenter, sprite.rect.size / PixelsPerUnit, 3);
        }

        private SpriteRenderer Draw(Transform parent, string name, Sprite sprite, Vector2 center, Vector2 size, int order)
        {
            var renderer = NewChild(parent, name).gameObject.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            PlaceSprite(renderer, sprite, center, size);
            return renderer;
        }

        private static void PlaceSprite(SpriteRenderer renderer, Sprite sprite, Vector2 center, Vector2 size)
        {
            renderer.sprite = sprite;
            Vector2 scale = size / sprite.bounds.size;
            renderer.transform.localPosition = center - (Vector2)sprite.bounds.center * scale;
            renderer.transform.localScale = new Vector3(scale.x, scale.y, 1f);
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

        private static StageSpriteLoop BuildLoop(SpriteRenderer renderer, string folder, bool playOnEnable = true,
            float framesPerSecond = 10f)
        {
            Sprite[] frames = ReadFrames(folder);
            renderer.sprite = frames[0];
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            var loop = renderer.gameObject.AddComponent<StageSpriteLoop>();
            var settings = new SerializedObject(loop);
            settings.FindProperty("playOnEnable").boolValue = playOnEnable;
            settings.FindProperty("framesPerSecond").floatValue = framesPerSecond;
            SetFrames(settings, "frames", frames);
            settings.ApplyModifiedPropertiesWithoutUndo();
            return loop;
        }

        private static Sprite[] ReadFrames(string folder)
        {
            Sprite[] frames = Directory.GetFiles($"{Props}/{folder}", "frame_*.png")
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => ReadSprite(path.Replace('\\', '/'), "Factory_Frame")).ToArray();
            if (frames.Length != 8)
                throw new InvalidDataException($"Expected eight animation frames in {folder}.");
            return frames;
        }

        private static void SetFrames(SerializedObject settings, string field, Sprite[] frames)
        {
            SerializedProperty list = settings.FindProperty(field);
            list.arraySize = frames.Length;
            for (int index = 0; index < frames.Length; index++)
                list.GetArrayElementAtIndex(index).objectReferenceValue = frames[index];
        }

        private static void Configure(Component owner, string property, UnityEngine.Object value)
        {
            var settings = new SerializedObject(owner);
            settings.FindProperty(property).objectReferenceValue = value;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Configure(Component owner, string property, bool value)
        {
            var settings = new SerializedObject(owner);
            settings.FindProperty(property).boolValue = value;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static int ClosestWidth(int width, params int[] sizes) =>
            sizes.OrderBy(size => Mathf.Abs(size - width)).First();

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
