# Shared room camera

All nine scenes use `RoomCameraController` in `Assets/Scripts/Runtime/Cameras/RoomCameraController.cs`. It is the common camera engine for Day3, StageOne, Day2, JumpPractice, Opening, IntroDemo, SkillSandbox and both template scenes. StageOne and Day2 camera Prefabs use the same component.

The controller keeps Day 3's room-based behavior: the camera stays at the current room's center, pans to a neighbouring grid cell over **0.35 seconds** with **OutQuad** easing, and cuts to non-neighbouring rooms. Small movements within a room do not move the camera. A motor respawn requests a cut, including when the destination happens to be a neighbouring room. Disabling the controller cancels its active pan and releases its motor event subscription.

## Scene configuration

| Scene | Frames | Behavior |
| --- | --- | --- |
| Day3 | 20 | Video-reference route with 20 × 11.25 rooms, including vertical connections; see [Day3](Day3.md) |
| StageOne | 4 | Four 20 × 11.25 rooms across the 80-unit office |
| Day2 | 8 | Eight 20 × 11.25 rooms across the 160-unit imported street |
| JumpPractice | 1 | One 20 × 11.25 room centered at the original origin |
| Opening, IntroDemo | 1 each | Fixed original presentation frame; intro animation remains owned by `IntroStage` |
| SkillSandbox | 1 | Fixed original sandbox frame |
| SampleScene, URP2DSceneTemplate | 1 each | Fixed reference frame |

`Target` selects the player or other transform whose room should be shown. Leave it empty for a fixed camera using the first frame. When the target has a `PlatformerMotor`, room selection uses its physics position so interpolation cannot delay a respawn cut.

Each entry in `Frames` has a name, an optional anchor transform, local bounds and a grid cell. Bounds are world coordinates when there is no anchor. StageOne's frames are anchored to the Night Office root; Day3's are anchored to the existing room transforms. Grid cells determine which transitions pan: their Manhattan distance must be one. Positions outside every configured frame keep the previous room visible.

Gameplay cameras fit their screen viewport and orthographic projection to the authored room. At other window aspect ratios the view stays centered, and the 2D renderer clears the unused margins to black. Adjacent pans and narrative focus use the same viewport. Fixed presentation frames keep their full-screen behavior. The room union also implements `ILevelBounds` for debug flight. Keep the stage progress component's `Level Camera` reference pointed at this controller.

## Adding a level

Add `RoomCameraController` to the level's Camera, assign its target, and fill in its room frames. Use a 20 × 11.25 frame for the project's 1280 × 720 room artwork at 64 pixels per unit. Keep one active camera controller per Camera.

Builders and runtime code can use the same API:

```csharp
var controller = camera.gameObject.AddComponent<RoomCameraController>();
controller.Configure(player.transform,
    RoomCameraController.HorizontalFrames("Office", levelRoot,
        new Rect(0f, 0f, 80f, 11.25f)));

// A title screen or a one-frame demonstration without a moving target:
controller.ConfigureFixedFrame(Vector2.zero, new Vector2(20f, 11.25f));
```

Call `Configure` when changing targets or room data at runtime; it refreshes bounds and subscriptions. Call `RefreshRooms` after moving room anchors at runtime. `RequestCut` snaps to the target's frame on the next late update. Tune `Pan Seconds` and `Pan Ease` on the controller.

The Day3 importer, Day2 builder, intro builder and skill-sandbox builder create this controller directly. The old `Day3RoomCamera`, `StageFollowCamera` and `RoomCamera` files remain as thin compatibility adapters for old external assets; they delegate to the shared engine and are not attached to any current scene or Prefab.

## Verification

`verification/shared-camera/scene-audit.txt` records the eight-scene script and reference audit. The `*-runtime.txt` reports cover every scene. StageOne and Day3 checks exercise room stability, adjacent pans at target 30/120 fps, distant cuts, neighbouring-room respawns, tween cancellation, 16:9/4:3/21:9/portrait framing and level bounds. Day3 also checks vertical room transitions. Runtime checks temporarily take over the player; stop Play mode afterwards.

The pre-migration scene, Prefab and script backups are in `verification/shared-camera/before/`.

Day2 was added afterwards. `verification/day2/scene-audit.txt` checks its eight camera frames, target and Prefab bindings; `route-verification.txt` records a continuous traversal across the eight-room street.
