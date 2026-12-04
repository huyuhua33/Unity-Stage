using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;

namespace OverMyDeadBody.Editor
{
    public static class Day3RoomArt
    {
        private const string Import = "Assets/Import/D3";
        private const string Prefabs = "Assets/Prefabs/Day3/ReferenceRooms";
        private const string Artwork = "Imported Room Art";
        private const float PixelsPerUnit = 64f;

        [MenuItem("Over My Dead Body/Day 3/Install Imported Room Art")]
        public static string Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before editing the room prefabs.");

            var pending = new List<(string path, GameObject root)>();
            int saved = 0;
            try
            {
                InstallCrumbleBox();
                for (int number = 0; number <= 10; number++)
                {
                    string path = $"{Prefabs}/Room L3-{number}.prefab";
                    GameObject root = PrefabUtility.LoadPrefabContents(path);
                    pending.Add((path, root));
                    Apply(root.GetComponent<Day3Room>());
                }

                foreach (var (path, root) in pending)
                {
                    if (!root.scene.isDirty)
                        continue;
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                    if (!success)
                        throw new IOException($"Could not save {path}.");
                    saved++;
                }
            }
            finally
            {
                foreach (var (_, root) in pending)
                    PrefabUtility.UnloadPrefabContents(root);
            }

            Debug.Log($"Day 3 room art saved to {saved} room prefabs.");
            return $"Updated {saved} room prefabs.";
        }

        internal static void Apply(Day3Room room)
        {
            if (!room.id.StartsWith("L3-", StringComparison.Ordinal) ||
                !int.TryParse(room.id.Substring(3), out int number) || number < 0 || number > 10)
                return;

            Transform existingArt = room.transform.Find(Artwork);
            var layout = new Layout(room, number);
            if (existingArt == null)
                layout.Apply();
            else if (number == 2 && existingArt.Find("掛鉤") == null)
                layout.AlignRoom2Crossing();
            else if (number == 8 && existingArt.Find("閘門") == null)
                layout.InstallRoom8Gate();

            layout.ConfigureAnimations();
            layout.MatchArtworkCollision();
            ConfigureDeathReactions(room);
            if (number == 4)
                foreach (var state in room.GetComponentsInChildren<WorldStageObject>(true))
                {
                    var settings = new SerializedObject(state);
                    settings.FindProperty("showOutline").boolValue = false;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
        }

        internal static void ConfigureDeathReactions(Day3Room room)
        {
            foreach (var danger in room.GetComponentsInChildren<Day3Danger>(true))
            {
                if (danger.name == "Hook Head Hazard")
                {
                    SetHazardReaction(danger, CharacterHazardKind.Generic);
                    continue;
                }
                if (!danger.name.StartsWith("Glass ^ ", StringComparison.Ordinal)) continue;

                var hazardArt = danger.transform.Cast<Transform>().Select(child => child.name).ToArray();
                bool isWastewater = hazardArt.Any(name =>
                    name is "廢水" or "污水左" or "污水右" or "污染槽" or "污染物" or "小污染物") ||
                    (room.id == "L3-7" && hazardArt.Contains("Hazard Art"));
                bool isDebris = hazardArt.Any(name => name.Contains("垃圾")) ||
                    (room.id is "L3-6" or "L3-9" && hazardArt.Contains("Hazard Art")) ||
                    (room.id == "L3-9" && danger.name is "Glass ^ (11,4)" or "Glass ^ (17,4)");
                if (isWastewater) SetHazardReaction(danger, CharacterHazardKind.Drown);
                else if (isDebris) SetHazardReaction(danger, CharacterHazardKind.Generic);
            }
        }

        internal static void SetHazardReaction(Day3Danger danger, CharacterHazardKind kind)
        {
            var settings = new SerializedObject(danger);
            settings.FindProperty("hazard").intValue = (int)kind;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void InstallCrumbleBox()
        {
            const string path = "Assets/Prefabs/Day3/Crumble Box.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var visual = root.transform.Find("Visual").GetComponent<SpriteRenderer>();
                Sprite intact = Layout.ReadSprite($"{Import}/拆圖層/3-6/木箱 120x40.png", "Day3_Panel1");
                bool changed = Layout.ConfigureBox(root.GetComponent<StageBreakaway>(), 1);
                if (visual.sprite != intact)
                {
                    visual.sprite = intact;
                    visual.transform.localPosition = Vector3.up * (20f / PixelsPerUnit);
                    float scale = intact.pixelsPerUnit / PixelsPerUnit;
                    visual.transform.localScale = new Vector3(scale, scale, 1f);
                    changed = true;
                }
                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                    if (!success)
                        throw new IOException($"Could not save {path}.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private sealed class Layout
        {
            private readonly Day3Room room;
            private readonly int number;
            private readonly Transform art;
            private readonly Material material;

            internal Layout(Day3Room room, int number)
            {
                this.room = room;
                this.number = number;
                art = room.transform.Find(Artwork) ?? Child(room.transform, Artwork);
                material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/Day3/Day3Sprites.mat");
            }

            internal void Apply()
            {
                foreach (Transform child in room.transform.Cast<Transform>().ToArray())
                    if (child.name == "Grid" || child.name == "Backdrop" || child.name == "Existing Room Artwork")
                        UnityEngine.Object.DestroyImmediate(child.gameObject);

                if (number == 0)
                {
                    Layer("3-0 背景", 0, 0, art, -100);
                    Layer("3-0 前景", 0, 399, art, -20);
                }
                else
                {
                    string separator = number == 1 ? "" : " ";
                    Paint("Background", ReadSprite($"{Import}/背景/3-{number}{separator}背景.jpg"), 0, 0, art, -100);
                    Layer("前景", 0, number == 1 ? 400 : 0, art, -20);
                }
                foreach (var renderer in room.staticLayers.GetComponentsInChildren<SpriteRenderer>(true))
                    if (renderer.name == "Surface" && renderer.transform.parent.name.StartsWith("# ", StringComparison.Ordinal))
                        renderer.enabled = false;

                switch (number)
                {
                    case 1:
                        Layer("平台", 200, 0);
                        Layer("大垃圾", 280, 591, Replace("Glass ^ (7,16)", "Existing Glass"));
                        Layer("小垃圾", 955, 399, Replace("Glass ^ (24,10)", "Existing Glass"));
                        break;
                    case 2:
                        Layer("垃圾1", 840, 171, Replace("Glass ^ (21,5)", "Existing Glass"));
                        Layer("垃圾2", 961, 170, Replace("Glass ^ (24,5)", "Existing Glass"));
                        Loop("廢水", "3-2廢水", 0, 586, Replace("Glass ^ (4,16)", "Existing Glass"));
                        Hide("Cart (5,10)", "Visual");
                        Layer("移動平台", 200, 0, Find("Cart (5,10)"), 2);
                        AlignRoom2Crossing();
                        Hide("= (28,1)", "Surface");
                        Hide("= (28,3)", "Surface");
                        break;
                    case 3:
                        Loop("輸送帶", "3-3 輸送帶", 761, 240, Replace("> (19,6)", "Surface", "Belt"));
                        Layer("彈跳沙發 120x64", 881, 626, Replace("S (22,16)", "Surface"), 2);
                        foreach (string foothold in new[] { "= (9,6)", "= (16,6)", "= (29,17)" })
                            Hide(foothold, "Surface");
                        break;
                    case 4:
                        Loop("小污染物", "3-4 小污染物", 800, 626, Replace("Glass ^ (20,16)", "Existing Glass"));
                        Loop("污染物", "3-4 污染物", 211, 323, Replace("Glass ^ (5,8)", "Existing Glass"));
                        Layer("小平台 120x30", 200, 240, Variant(room.drunkLayers.transform, '#', 5, 6, 3));
                        Layer("小平台 120x30", 400, 240, Variant(room.drunkLayers.transform, '#', 10, 6, 3));
                        break;
                    case 5:
                        Loop("污水左", "3-5 污水左", 22, 628, Replace("Glass ^ (1,16)", "Existing Glass"), 418);
                        Loop("污水右", "3-5 污水右", 760, 628, Replace("Glass ^ (19,16)", "Existing Glass"), 320);
                        // The current route has a solid tile immediately to the left of the belt.
                        Loop("輸送帶", "3-5 輸送帶", 440, 616, Replace("> (12,16)", "Surface", "Belt"));
                        break;
                    case 6:
                        Layer("小垃圾左", 793, 373, Replace("Glass ^ (20,10)", "Existing Glass"));
                        Layer("小垃圾右", 901, 375, Replace("Glass ^ (23,10)", "Existing Glass"));
                        Loop("輸送帶", "3-6 輸送帶", 1081, 400, Replace("> (27,10)", "Surface", "Belt"));
                        for (int i = 0; i < 3; i++)
                            Reskin("Crumble Box", $"Crumble Box ({24 + i},10)", "木箱 120x40", 960 + 40 * i, 400, $"Day3_Panel{i}");
                        break;
                    case 7:
                        Layer("金屬踏板", 359, 351, Variant(room.soberLayers.transform, '=', 9, 9, 3));
                        Hide("= (25,2)", "Surface");
                        break;
                    case 8:
                        InstallRoom8Gate();
                        Layer("彈跳沙發 120x64", 43, 620, Replace("S (1,16)", "Surface"), 2);
                        Loop("污染槽", "3-8 污染物", 721, 281, Replace("Glass ^ (18,7)", "Existing Glass"));
                        Loop("開關", "3-8 開關", 75, 45, Replace("Sensor H (2,10)", "Sensor Field"));
                        Layer("平台 360x24", 200, 481, Replace("g (5,12)", "Surface"), 2);
                        Reskin("Swivel Chair", "Swivel Chair (16,15)", "轉椅", 620, 538);
                        foreach (string foothold in new[] { "= (10,6)", "= (7,8)", "= (11,10)", "= (25,16)", "= (25,17)" })
                            Hide(foothold, "Surface");
                        break;
                    case 9:
                        Layer("平台前半 160x24", 240, 171);
                        Transform platform = Variant(room.soberLayers.transform, "#^", 10, 4, 13);
                        Layer("平台後半 560x24", 400, 171, platform, 2);
                        Layer("垃圾左", 434, 140, platform, 3);
                        Layer("垃圾右", 719, 143, platform, 3);
                        Loop("輸送帶", "3-9 輸送帶", 720, 357, Variant(room.drunkLayers.transform, '<', 18, 9, 7));
                        Layer("彈跳沙發 120x64", 560, 625, Replace("S (14,16)", "Surface"), 5);
                        InstallFallingLamp();
                        break;
                    case 10:
                        Loop("污水左", "3-10 污水左", 30, 576, Replace("Glass ^ (1,14)", "Existing Glass"));
                        Loop("污水右", "3-10 污水右", 799, 573, Replace("Glass ^ (20,15)", "Existing Glass"));
                        Loop("開關", "3-10 開關", 707, 496, Replace("Sensor H (18,13)", "Sensor Field"));
                        Layer("平台 360x24", 800, 389, Replace("g (20,10)", "Surface"), 2);
                        break;
                }

                MarkDirty();
            }

            private static void FitSurface(SpriteRenderer surface, Sprite sprite, Vector2 colliderSize, float height)
            {
                surface.sprite = sprite;
                surface.drawMode = SpriteDrawMode.Simple;
                surface.color = Color.white;
                surface.transform.localPosition = Vector3.up * (colliderSize.y - height) * 0.5f;
                surface.transform.localScale = new Vector3(colliderSize.x / sprite.bounds.size.x, height / sprite.bounds.size.y, 1f);
            }

            internal void MatchArtworkCollision()
            {
                bool changed = false;
                switch (number)
                {
                    case 0:
                        // Continue the front walkway across the painted steps at the same height.
                        var walkway = art.Find("Flat walkway")?.GetComponent<SpriteRenderer>();
                        if (walkway == null)
                            walkway = Paint("Flat walkway", ReadSprite(SpritePath("3-0 前景"), "Day3_FlatWalkway"), 0, 676, art, -19);
                        if (!walkway.flipX)
                        {
                            walkway.flipX = true;
                            changed = true;
                        }
                        changed |= SetBox("# (0,17)", new Rect(0f, 676f, 1280f, 44f));
                        changed |= SetPosition(room.transform.Find("Spawn"), 500f, 676f - 0.77f * PixelsPerUnit);
                        // The painted wall at the warehouse entrance forms the climb out of the tutorial.
                        const float wallTop = 403f;
                        changed |= EnsureSolid("Warehouse entrance wall", new Rect(1085f, wallTop, 195f, 720f - wallTop));
                        changed |= SetBox(room.transform.Find("right Exit").GetComponent<BoxCollider2D>(),
                            new Rect(1273.6f, 0f, 8.96f, wallTop));
                        if (art.Find("Body Placement Guide") == null)
                        {
                            var guide = Child(art, "Body Placement Guide").gameObject.AddComponent<SpriteRenderer>();
                            SetPosition(guide.transform, 1000f, 580f);
                            guide.transform.localScale = Vector3.one * 0.46666667f;
                            guide.sprite = ReadSprite("Assets/Art/Characters/Protagonist/Variants/Teal/Fall/fall_8.png");
                            guide.color = new Color32(155, 255, 236, 175);
                            guide.sortingOrder = 12;
                            changed = true;
                        }
                        break;
                    case 2:
                        var water = Find("廢水").GetComponent<SpriteRenderer>();
                        Vector3 previousWaterPosition = water.transform.position;
                        SetSprite(water, water.sprite, 0, 586);
                        changed |= water.transform.position != previousWaterPosition;
                        break;
                    case 5:
                        changed |= AlignRoom5Belt();
                        break;
                    case 6:
                        changed |= EnsureSolid("Pit floor", new Rect(960f, 600f, 120f, 40f));
                        AlignHazard("Glass ^ (24,15)", ReadSprite(SpritePath("垃圾120x40")),
                            960, 560, 4, new Rect(972, 576, 96, 24), ref changed);
                        break;
                    case 7:
                        var oldLanding = Find("# (0,9)").GetComponent<BoxCollider2D>();
                        if (oldLanding.enabled)
                        {
                            oldLanding.enabled = false;
                            changed = true;
                        }
                        changed |= SetPosition(room.transform.Find("Spawn"), 60f, 400f - 0.77f * PixelsPerUnit);
                        Transform bottle = Find("Anchor Bottle (3,8)");
                        if (SetPosition(bottle, 140f, 400f))
                        {
                            PrefabUtility.RecordPrefabInstancePropertyModifications(bottle);
                            changed = true;
                        }
                        for (int column = 9; column <= 11; column++)
                            changed |= SetBox($"= ({column},9)", new Rect(column * 40f, 352f, 40f, 5f));
                        var frames = ReadFrames("3-7 廢水");
                        var wastewater = AlignHazard("Glass ^ (5,15)", frames[0], 200, 529, -21,
                            new Rect(212, 600, 1016, 40), ref changed);
                        ConfigureLoop(wastewater, frames, playOnEnable: true, 1f / 0.15f, ref changed);
                        break;
                    case 9:
                        changed |= SetBox("# (4,17)", new Rect(160f, 650f, 1120f, 70f));
                        var trash = ReadSprite(SpritePath("垃圾_480px"));
                        AlignHazard("Glass ^ (4,16)", trash, 160, 602, 4,
                            new Rect(172, 626, 456, 24), ref changed);
                        AlignHazard("Glass ^ (17,16)", trash, 760, 602, 4,
                            new Rect(772, 626, 456, 24), ref changed);
                        changed |= SetBox("S (14,16)", new Rect(640f, 590f, 120f, 60f));
                        var sofa = Find("S (14,16)").Find("彈跳沙發 120x64").GetComponent<SpriteRenderer>();
                        var previousPosition = sofa.transform.position;
                        SetSprite(sofa, sofa.sprite, 640, 586);
                        changed |= sofa.transform.position != previousPosition;
                        break;
                    case 10:
                        changed |= DressStop("# (10,13)");
                        changed |= EnsureSolid("Exit landing", new Rect(1160f, 240f, 120f, 40f));
                        // The doorway shelf is painted in both grades. The shared landing replaces the old drunk tiles.
                        for (int column = 30; column <= 31; column++)
                        {
                            var tile = room.drunkLayers.transform.Find($"Drunk # ({column},6)");
                            if (tile == null || !tile.gameObject.activeSelf) continue;
                            tile.gameObject.SetActive(false);
                            changed = true;
                        }
                        break;
                }
                if (changed)
                    MarkDirty();
            }

            private bool DressStop(string name)
            {
                Transform tile = Find(name);
                var surface = (tile.Find("Surface") ?? Child(tile, "Surface")).gameObject;
                if (!surface.TryGetComponent(out SpriteRenderer renderer))
                    renderer = surface.AddComponent<SpriteRenderer>();
                Sprite steel = ReadSprite($"{Import}/拆圖層/3-4/前景.png", "Day3_SteelBlock");
                if (renderer.sprite == steel && renderer.enabled)
                    return false;

                var size = tile.GetComponent<BoxCollider2D>().size;
                renderer.sharedMaterial = material;
                FitSurface(renderer, steel, size, size.y);
                renderer.enabled = true;
                return true;
            }

            private bool AlignRoom5Belt()
            {
                bool changed = false;
                foreach (string name in new[] { "污水左", "污水右" })
                {
                    var water = Find(name).GetComponent<SpriteRenderer>();
                    if (water.sortingOrder == -21) continue;
                    water.sortingOrder = -21;
                    changed = true;
                }
                foreach (int column in new[] { 16, 18 })
                {
                    var bottle = Find($"Anchor Bottle ({column},15)");
                    if (!SetPosition(bottle, column * 40 + 20, 616f)) continue;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(bottle);
                    changed = true;
                }
                return changed;
            }

            private SpriteRenderer AlignHazard(string name, Sprite sprite, int x, int y, int order,
                Rect collision, ref bool changed)
            {
                var hazard = Find(name);
                changed |= SetBox(hazard.GetComponent<BoxCollider2D>(), collision);
                var visual = hazard.Find("Hazard Art");
                if (visual == null)
                {
                    visual = hazard.Find("Existing Glass");
                    visual.name = "Hazard Art";
                    changed = true;
                }
                var renderer = visual.GetComponent<SpriteRenderer>();
                Vector3 position = visual.position;
                Vector3 scale = visual.localScale;
                if (renderer.sprite != sprite || renderer.drawMode != SpriteDrawMode.Simple ||
                    renderer.sharedMaterial != material || renderer.sortingOrder != order || !renderer.enabled)
                {
                    renderer.sharedMaterial = material;
                    renderer.sortingOrder = order;
                    renderer.enabled = true;
                    changed = true;
                }
                SetSprite(renderer, sprite, x, y);
                changed |= visual.position != position || visual.localScale != scale;
                return renderer;
            }

            private bool EnsureSolid(string name, Rect pixels)
            {
                Transform parent = room.staticLayers.transform;
                Transform existing = parent.Find(name);
                if (existing != null)
                    return SetBox(existing.GetComponent<BoxCollider2D>(), pixels);

                var box = Child(parent, name).gameObject.AddComponent<BoxCollider2D>();
                SetBox(box, pixels);
                return true;
            }

            private bool SetBox(string name, Rect pixels) => SetBox(Find(name).GetComponent<BoxCollider2D>(), pixels);

            private bool SetBox(BoxCollider2D box, Rect pixels)
            {
                Vector2 size = pixels.size / PixelsPerUnit;
                Vector2 offset = box.transform.InverseTransformPoint(RoomPixel(pixels.center.x, pixels.center.y));
                if (box.size == size && box.offset == offset) return false;
                box.size = size;
                box.offset = offset;
                return true;
            }

            private bool SetPosition(Transform target, float x, float y)
            {
                Vector3 position = RoomPixel(x, y);
                position.z = target.position.z;
                if (target.position == position) return false;
                target.position = position;
                return true;
            }

            private Vector3 RoomPixel(float x, float y) => room.transform.TransformPoint(new Vector2(x, 720f - y) / PixelsPerUnit);

            internal void ConfigureAnimations()
            {
                bool changed = false;
                foreach (var loop in room.GetComponentsInChildren<StageSpriteLoop>(true))
                {
                    var settings = new SerializedObject(loop);
                    var frames = settings.FindProperty("frames");
                    if (frames.arraySize == 0)
                        continue;

                    string path = AssetDatabase.GetAssetPath(frames.GetArrayElementAtIndex(0).objectReferenceValue);
                    string folder = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)));
                    float seconds = folder switch
                    {
                        "3-2廢水" => 0.15f,
                        "3-3 輸送帶" or "3-5 輸送帶" or "3-9 輸送帶" => 0.05f,
                        "3-4 小污染物" or "3-4 污染物" => 0.12f,
                        "3-5 污水右" or "3-5 污水左" or "3-8 污染物" or
                        "3-10 污水右" or "3-10 污水左" => 0.09f,
                        "3-6 輸送帶" => 0.07f,
                        _ => 0f
                    };
                    if (seconds == 0f)
                        continue;

                    settings.FindProperty("framesPerSecond").floatValue = 1f / seconds;
                    changed |= settings.ApplyModifiedPropertiesWithoutUndo();
                }

                foreach (var bounce in room.GetComponentsInChildren<Day3Bounce>(true))
                {
                    var visual = (bounce.transform.Find("彈跳沙發 120x64") ?? bounce.transform.Find("Surface"))
                        .GetComponent<SpriteRenderer>();
                    var loop = ConfigureLoop(visual, ReadFrames("3-3 彈跳沙發"), playOnEnable: false, 10f,
                        ref changed, new[] { 0.10f, 0.06f, 0.06f, 0.08f, 0.06f, 0.06f, 0.08f, 0.10f });
                    var settings = new SerializedObject(bounce);
                    settings.FindProperty("animationFrames").objectReferenceValue = loop;
                    changed |= settings.ApplyModifiedPropertiesWithoutUndo();
                }

                if (number > 10)
                {
                    foreach (var belt in room.GetComponentsInChildren<PlatformSurface2D>(true))
                    {
                        var surface = belt.transform.Find("Surface").GetComponent<SpriteRenderer>();
                        ConfigureLoop(surface, ReadFrames("3-9 輸送帶"), playOnEnable: true, 20f, ref changed);
                    }
                }

                if (room.TryGetComponent(out Day3Circuit circuit))
                    ConfigureSwitches(circuit, ref changed);
                if (number == 6)
                    for (int i = 0; i < 3; i++)
                        changed |= ConfigureBox(Find($"Crumble Box ({24 + i},10)").GetComponent<StageBreakaway>(), i);
                if (number == 9)
                    ConfigureFallingLamp(ref changed);

                if (changed)
                    MarkDirty();
            }

            internal static bool ConfigureBox(StageBreakaway box, int panel)
            {
                var settings = new SerializedObject(box);
                AssignFrames(settings.FindProperty("breakFrames"), ReadFrames("3-6 木箱", $"Day3_Panel{panel}"));
                settings.FindProperty("framesPerSecond").floatValue = 1f / 0.07f;
                return settings.ApplyModifiedPropertiesWithoutUndo();
            }

            private void ConfigureSwitches(Day3Circuit circuit, ref bool changed)
            {
                var settings = new SerializedObject(circuit);
                var sensors = settings.FindProperty("sensors");
                for (int i = 0; i < sensors.arraySize; i++)
                {
                    var sensor = sensors.GetArrayElementAtIndex(i);
                    if (sensor.FindPropertyRelative("field").objectReferenceValue is not BoxCollider2D field)
                        continue;

                    var frames = ReadFrames(number == 8 ? "3-8 開關" : "3-10 開關");
                    var artwork = field.transform.Find("開關") ?? field.transform.Find("Switch Indicator");
                    SpriteRenderer renderer;
                    if (artwork != null)
                        renderer = artwork.GetComponent<SpriteRenderer>();
                    else
                    {
                        renderer = Child(field.transform, "Switch Indicator").gameObject.AddComponent<SpriteRenderer>();
                        renderer.sharedMaterial = material;
                        renderer.sortingOrder = 4;
                        renderer.transform.localPosition = field.offset;
                        renderer.transform.localScale = Vector3.one * (field.size.y * 0.75f / frames[0].bounds.size.y);
                        changed = true;
                    }
                    var loop = ConfigureLoop(renderer, frames, playOnEnable: true, 4f, ref changed);
                    sensor.FindPropertyRelative("indicator").objectReferenceValue = loop;
                    sensor.FindPropertyRelative("litFrame").intValue = 4;
                }
                changed |= settings.ApplyModifiedPropertiesWithoutUndo();
            }

            private void ConfigureFallingLamp(ref bool changed)
            {
                var lamp = Find("Falling Sign L (23,6)");
                var cables = lamp.parent.Find("Lamp Cables");
                if (cables == null)
                {
                    var sprite = ReadSprite($"{Import}/逐格物件/3-9 燈/frames/lamp_fall_break_15.png", "Day3_LampCables");
                    var renderer = Paint("Lamp Cables", sprite, 944, 45, lamp.parent, 10);
                    cables = renderer.transform;
                    cables.gameObject.SetActive(false);
                    changed = true;
                }

                var settings = new SerializedObject(lamp.GetComponent<Day3Faller>());
                // The last source frame contains only the hanging cables, so the hitbox keeps a visible head.
                var frames = ReadFrames("3-9 燈", "Day3_LampHead", lastFrame: 14);
                AssignFrames(settings.FindProperty("fallingFrames"), frames);
                settings.FindProperty("hangingCables").objectReferenceValue = cables.gameObject;
                changed |= settings.ApplyModifiedPropertiesWithoutUndo();
            }

            private static StageSpriteLoop ConfigureLoop(SpriteRenderer renderer, Sprite[] frames, bool playOnEnable,
                float rate, ref bool changed, float[] durations = null)
            {
                if (!renderer.TryGetComponent(out StageSpriteLoop loop))
                {
                    loop = renderer.gameObject.AddComponent<StageSpriteLoop>();
                    changed = true;
                }
                if (renderer.sprite != frames[0])
                {
                    renderer.sprite = frames[0];
                    changed = true;
                }
                var settings = new SerializedObject(loop);
                AssignFrames(settings.FindProperty("frames"), frames);
                settings.FindProperty("framesPerSecond").floatValue = rate;
                settings.FindProperty("playOnEnable").boolValue = playOnEnable;
                if (durations != null)
                {
                    var property = settings.FindProperty("frameDurations");
                    property.arraySize = durations.Length;
                    for (int i = 0; i < durations.Length; i++)
                        property.GetArrayElementAtIndex(i).floatValue = durations[i];
                }
                changed |= settings.ApplyModifiedPropertiesWithoutUndo();
                return loop;
            }

            private void MarkDirty()
            {
                EditorUtility.SetDirty(room);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
            }

            internal void AlignRoom2Crossing()
            {
                Transform hook = Replace("Glass ^ (11,8)", "Existing Glass");
                Transform hookArt = hook.Find("掛鉤");
                if (hookArt == null)
                    Layer("掛鉤", 480, 0, art);
                else
                    hookArt.SetParent(art, true);

                // The metal hook occupies y=250–320 in the reference, above a standing rider.
                hook.name = "Hook Head Hazard";
                hook.position = room.transform.TransformPoint(new Vector2(500f, 435f) / PixelsPerUnit);
                var danger = hook.GetComponent<BoxCollider2D>();
                danger.offset = Vector2.zero;
                danger.size = new Vector2(36f, 70f) / PixelsPerUnit;

                var cart = Find("Cart (5,10)");
                var deck = cart.GetComponent<BoxCollider2D>();
                deck.offset = new Vector2(40f / PixelsPerUnit, deck.offset.y);
                deck.size = new Vector2(120f / PixelsPerUnit, deck.size.y);
                PrefabUtility.RecordPrefabInstancePropertyModifications(deck);

                // At either end, the edge of the deck meets the end of the landing.
                float deckCenter = room.transform.InverseTransformPoint(cart.TransformPoint(deck.offset)).x;
                float halfWidth = deck.size.x * 0.5f;
                var shuttle = cart.GetComponent<ShuttlePlatform2D>();
                var travel = new SerializedObject(shuttle);
                travel.FindProperty("leftTravel").floatValue = deckCenter - (160f / PixelsPerUnit + halfWidth);
                travel.FindProperty("rightTravel").floatValue = (600f / PixelsPerUnit - halfWidth) - deckCenter;
                travel.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(shuttle);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
            }

            internal void InstallRoom8Gate()
            {
                var bottomGate = Replace("G (30,4)", "Surface");
                Hide("G (30,2)", "Surface");
                Hide("G (30,3)", "Surface");
                Transform cone = bottomGate.Find("三角錐");
                if (cone != null)
                    UnityEngine.Object.DestroyImmediate(cone.gameObject);

                var renderer = Paint("閘門", ReadSprite(SpritePath("閘門")), 1185, 64, art, 4);
                var visual = renderer.gameObject.AddComponent<Day3GateVisual>();
                var settings = new SerializedObject(visual);
                AssignFrames(settings.FindProperty("loweringFrames"), ReadFrames("3-8 閘門下降"));
                AssignFrames(settings.FindProperty("warningFrames"), ReadFrames("3-8 閘門燈閃"));
                settings.ApplyModifiedPropertiesWithoutUndo();

                var circuit = new SerializedObject(room.GetComponent<Day3Circuit>());
                var gates = circuit.FindProperty("gates");
                for (int i = 0; i < gates.arraySize; i++)
                {
                    var gate = gates.GetArrayElementAtIndex(i);
                    if (gate.FindPropertyRelative("content").objectReferenceValue != bottomGate.gameObject)
                        continue;

                    gate.FindPropertyRelative("visual").objectReferenceValue = visual;
                    circuit.ApplyModifiedPropertiesWithoutUndo();
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
                    return;
                }
                throw new InvalidDataException("L3-8: gate visual has no matching circuit gate.");
            }

            private void InstallFallingLamp()
            {
                Transform sign = Find("Falling Sign L (23,6)");
                // The bottom pivot keeps the moving trigger at the lamp head.
                var renderer = sign.GetComponent<SpriteRenderer>();
                renderer.sprite = ReadSprite(SpritePath("燈 80x212"), "Day3_Lamp");
                renderer.size = new Vector2(80, 212) / PixelsPerUnit;
                renderer.color = Color.white;
                Vector3 position = sign.localPosition;
                position.x = 1000 / PixelsPerUnit;
                position.y = (720 - 257) / PixelsPerUnit;
                sign.localPosition = position;
            }

            private void Reskin(string prefab, string objectName, string layer, int x, int y, string spriteName = null)
            {
                var visual = Find(objectName).Find("Visual").GetComponent<SpriteRenderer>();
                if (!PrefabUtility.IsPartOfPrefabInstance(visual))
                    throw new InvalidOperationException($"{room.id}: {prefab} should be a nested prefab.");
                SetSprite(visual, ReadSprite(SpritePath(layer), spriteName), x, y);
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual.transform);
            }

            private Transform Variant(Transform layer, char tile, int x, int row, int width) =>
                Variant(layer, tile.ToString(), x, row, width);

            private Transform Variant(Transform layer, string tiles, int x, int row, int width, int height = 1)
            {
                Transform content = null;
                for (int y = row; y < row + height; y++)
                for (int column = x; column < x + width; column++)
                {
                    Transform observer = tiles
                        .Select(tile => layer.Find($"{layer.name} {tile} ({column},{y})"))
                        .FirstOrDefault(candidate => candidate != null)
                        ?? throw new InvalidDataException($"{room.id}: missing {layer.name} tile ({column},{y}).");
                    Transform tileContent = observer.Find("Content");
                    foreach (var renderer in tileContent.GetComponentsInChildren<SpriteRenderer>(true))
                        renderer.enabled = false;
                    if (content == null)
                    {
                        content = tileContent;
                        continue;
                    }

                    foreach (Transform child in tileContent.Cast<Transform>().ToArray())
                        child.SetParent(content, false);
                    UnityEngine.Object.DestroyImmediate(observer.gameObject);
                }
                return content;
            }

            private string SpritePath(string name) => $"{Import}/拆圖層/3-{number}/{name}.png";

            private void Layer(string name, int x, int y, Transform parent = null, int order = 0) =>
                Paint(name, ReadSprite(SpritePath(name)), x, y, parent ?? art, order);

            private void Loop(string name, string folder, int x, int y, Transform parent, int width = 0)
            {
                Sprite[] frames = ReadFrames(folder);
                var renderer = Paint(name, frames[0], x, y, parent, 2, width);
                var component = renderer.gameObject.AddComponent<StageSpriteLoop>();
                var settings = new SerializedObject(component);
                AssignFrames(settings.FindProperty("frames"), frames);
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            private static Sprite[] ReadFrames(string folder, string spriteName = null, int lastFrame = int.MaxValue) =>
                Directory.GetFiles($"{Import}/逐格物件/{folder}/frames", "*.png")
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .Take(lastFrame)
                    .Select(path => ReadSprite(path.Replace('\\', '/'), spriteName)).ToArray();

            private static void AssignFrames(SerializedProperty sprites, Sprite[] frames)
            {
                if (frames.Length == 0)
                    throw new InvalidDataException($"No sprites for {sprites.propertyPath}.");
                sprites.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                    sprites.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }

            internal static Sprite ReadSprite(string path, string name = null)
            {
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                if (name == null && sprites.Length == 1)
                    return sprites[0];
                name ??= sprites.Any(sprite => sprite.name == "Day3_Full")
                    ? "Day3_Full"
                    : Path.GetFileNameWithoutExtension(path) + "_0";
                return sprites.FirstOrDefault(sprite => sprite.name == name)
                    ?? throw new InvalidDataException($"Missing room artwork sprite {name} in {path}.");
            }

            private SpriteRenderer Paint(string name, Sprite sprite, int x, int y, Transform parent, int order, int width = 0)
            {
                var renderer = Child(parent, name).gameObject.AddComponent<SpriteRenderer>();
                renderer.sharedMaterial = material;
                renderer.sortingOrder = order;
                SetSprite(renderer, sprite, x, y, width);
                return renderer;
            }

            private void SetSprite(SpriteRenderer renderer, Sprite sprite, int x, int y, int width = 0)
            {
                renderer.sprite = sprite;
                renderer.drawMode = SpriteDrawMode.Simple;
                float stretch = width > 0 ? width / sprite.rect.width : 1f;
                var pivotInRoom = new Vector2(x + sprite.pivot.x * stretch, 720 - y - sprite.rect.height + sprite.pivot.y);
                renderer.transform.position = room.transform.TransformPoint(pivotInRoom / PixelsPerUnit);
                float scale = sprite.pixelsPerUnit / PixelsPerUnit;
                renderer.transform.localScale = new Vector3(stretch * scale, scale, 1f);
            }

            private Transform Find(string name) =>
                room.GetComponentsInChildren<Transform>(true).SingleOrDefault(item => item.name == name) ??
                throw new InvalidDataException($"{room.id}: missing {name}.");

            private Transform Replace(string name, params string[] placeholders)
            {
                Transform target = Find(name);
                foreach (string placeholder in placeholders)
                    if (target.Find(placeholder) is Transform visual)
                        visual.GetComponent<SpriteRenderer>().enabled = false;
                return target;
            }

            private void Hide(string name, string placeholder) => Replace(name, placeholder);

            private static Transform Child(Transform parent, string name)
            {
                var child = new GameObject(name).transform;
                child.SetParent(parent, false);
                return child;
            }
        }
    }
}
