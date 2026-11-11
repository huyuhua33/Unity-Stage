# Over My Dead Body · Unity 試玩

用 Unity 6000.5.5f1 開啟 `Unity Stage`。在 Project 視窗開啟 `Assets/OverMyDeadBody/Scenes/StageOne.unity`，按 Play 並讓 Game 視窗取得焦點。從 `Opening.unity` 播放時，`Esc` 可直接跳到標題，再按鍵或點擊進入第一關。Build Profiles 以 `Opening` 為第一個場景。

| 操作 | 行為 |
| --- | --- |
| A／D 或 ←／→ | 左右移動 |
| 空白鍵、W 或 ↑ | 起跳。放開後在空中再按一次可二段跳，落地重置 |
| R | 從關卡起點重玩 |

## 第一關 · 夜間辦公室

在 Game 視窗按 **G** 切換無敵飛行。用 WASD 或方向鍵穿越地形，按住 Shift 加速。飛行時會跳過傷害、檢查點與出口觸發。在空曠處再按 G 恢復正常移動，或按 R 回到起點並退出飛行。

跳過碎玻璃，踩紙箱到通風口，再經服務走廊或密道前往樓梯。輸送帶向左推，燈管閃爍後墜落，轉椅會來回滑動。搭乘移動平台跨過斷裂樓梯，走進電梯即可完成。碰到危險物件會回到最近的檢查點。

紙箱與斷裂樓梯會在玩家站穩一小段時間後掉落。提前跳開會取消倒數。掉落約三秒後，原位置空出時會恢復。

| 要修改的內容 | 在哪裡改 |
| --- | --- |
| 地形的位置與碰撞 | `01 - Night Office > Terrain Sections (40 px Grid)`。移動整個地形物件可同時移動圖面與碰撞。原圖每 40 像素是 0.625 Unity 單位 |
| 平台、樓梯、紙箱與輸送帶 | `Prefabs/StageOne` 中的 `Moving Platform`、`Lower Stair`、`Upper Stair`、`Falling Stair`、`Carton` 與 `Conveyor` 可拖入場景使用。場景中的實例位於 `Gameplay Objects` |
| 移動平台、輸送帶與轉椅 | 移動物件設定起點，調整 `Platform Surface 2D > Travel`、`Seconds Per Leg` 和 `Dwell Seconds` 設定終點與時間。輸送帶速度與方向由 `Belt Speed` 設定 |
| 紙箱、通風口、斷梯和燈管 | `Stage Breakaway > Warning Seconds` 控制預警時間，`Restore Seconds` 控制恢復時間。`Stage Falling Light` 可調觸發距離、預警時間與落下距離 |
| 檢查點與電梯出口 | `Stage Flow` 下的物件。移動檢查點會一起移動觸發區和重生位置 |

## 跳躍練習

開啟 `JumpPractice.unity` 可單獨練習跑跳。

第一個缺口可單跳跨越，第二個高台可從下方穿過，接近第一跳最高點時再跳一次即可登上。穿過右側出口會顯示完成提示，掉入缺口會回到起點。

## 在 Unity 裡修改

| 要修改的內容 | 在哪裡改 |
| --- | --- |
| 開場、標題到關卡的路徑 | `Opening` 中的 `IntroStage` 透過 **On Gameplay** 呼叫 `SceneFlowManager.LoadGameplay`。Manager 的 **Gameplay Scene** 填 Build Profiles 中已啟用的場景路徑 |
| 按鍵與輸入事件 | `Assets/Settings/InputSystem_Actions.inputactions` 的 `Player` action map。Runner 上的 `PlayerInput` 把 Move、Jump、Restart 交給 `PlatformerInput` |
| 移速、跳高、輸入緩衝 | `Prefabs/Runner.prefab` 的 `PlatformerMotor`，以及同物件的 `Rigidbody2D > Gravity Scale`。Motor 只在物理更新時推進移動，並依腳下接觸重置空中跳 |
| 角色姿勢與跑步影格 | `Animation/Runner.controller` 和同資料夾的三個 clips。Visual 上的 `RunnerAnimator` 將速度與接地狀態送給 Animator。Idle 和 Air 各取一張既有跑步圖當姿勢 |
| 平台位置與碰撞 | `JumpPractice > Platforms`。各平台以 `BoxCollider2D` 定義碰撞，調整大小時也要同步縮放其 Body、Top Edge 和 Bottom Edge；高台另有 `PlatformEffector2D` |
| 出生點、重生與出口 | 移動 `Spawn Point` 或調整 `Practice Room Manager > Fall Limit`。Manager 監聽 Restart，`Exit Goal` 則透過 **On Reached** 顯示完成提示 |

使用的 skills 為 `router`、`find-skills`、`unity-csharp-scripting`、`unity-input-system`、`unity-animation`、`unity-build-pipeline` 與 `platformer`。場景、Prefab、動畫與事件接線可直接在 Unity Editor 編輯。

## Interactive intro stage

Open `Assets/OverMyDeadBody/Scenes/IntroDemo.unity` and press Play. Click the Game view to give it keyboard focus.

The reference is `Comp 1 (1) (1).mp4` (20 seconds, 24 fps). This prefab recreates the office zoom, dialogue typing, camera drift, closing bars, blackout, title pulse and seven-frame running character from the supplied source art. The title waits for input instead of using the movie's fixed timing. The gameplay office uses the available Scene 01 illustration; it differs from the wide office background in the movie. No soundtrack is included.

Dialogue uses 64-point text at the 1920×1080 reference size (previously 38), vertically centered in the dialogue panel. `ResponsiveBlinkFrame` reproduces the sampled 6.0–8.75 second blink sequence: close, reopen, close again, reopen slightly, then close completely. Its bars are sized from the current camera viewport every frame rather than fixed 1920×1080 dimensions, including after window resizing or moving/scaling the stage. Assign the presentation Canvas's World Camera or the component's Target Camera when integrating; otherwise it uses Camera.main, falling back to Canvas bounds if no camera exists. Disable Cover Camera Viewport to constrain the effect to the Canvas itself. Closure is editable as an AnimationCurve.

`Over My Dead Body > Update Dialogue and Blink` updates the existing generated prefab without rebuilding the rest of the stage. Play-mode verification in `PresentationVerification.Verify()` checks full blackout at 16:9, 4:3, 21:9 and portrait ratios, reference blink timings and transition resets. Rendered comparison images are saved under the workspace's `verification/presentation` folder.

## Controls

On the title screen, the street background swaps between `Scene 04.png` (lights off) and `Scene 05.png` (lights on). `Title.png` is shown only with the lit frame, so the lettering and both street lights flash together twice before staying lit, matching the reference. The prompt and runner remain visible through the flicker.

- Enter / left click: reveal the current line, then advance the intro.
- Esc: skip to title. Any key / click at title: begin gameplay.
- A/D or arrows: walk. Space/W/up: jump.
- E / Enter / click near the right edge: finish and invoke On Exit.
- R: replay from the beginning.

## Drop into another scene

Drag `Prefabs/OMDB_InteractiveIntro.prefab` into the Hierarchy. Its world-space Canvas occupies 19.2 × 10.8 Unity units at root scale 1. Move, rotate or uniformly scale the prefab root to place the complete stage. An existing camera must face its front; the demo uses an orthographic camera at (0,0,-10), size 5.65. The prefab contains no camera, lighting, EventSystem, audio listener, or global time changes. Adjust Canvas sorting order for your scene.

`IntroStage` exposes On Title, On Gameplay and On Exit UnityEvents in the Inspector. Connect On Exit to your existing scene loader or enable the next scene's root. It fires once per playthrough. The prefab can coexist with additive scenes; there are no hardcoded scene names or scene searches in runtime code. Disable `keyboardControl` for additional instances or an external controller, then call `SetMove(float)` continuously (including zero on release), `Jump()`, `Advance()`, `SkipToTitle()`, `BeginGameplay()` or `Replay()`. An external UI can call the same methods.

Movement is a local, kinematic presentation controller with a floor, horizontal bounds and jump gravity. It does not use Rigidbody2D or collide with the host scene's terrain. For an existing platformer, connect On Gameplay to activate that player and hide this stage or its Controllable Runner. Tune walk speed, jump speed, gravity, ground and bounds on IntroStage. Unity's Input System package is required.

## Rebuild / export

The prefab and demo are already generated. `Over My Dead Body > Build Intro Prefab and Demo` rebuilds them from source artwork (overwriting generated prefab/demo assets). It opens the demo additively and leaves existing scenes intact. The adjacent `OMDB_InteractiveIntro.unitypackage` includes dependent artwork, font, runtime code, prefab and demo; import into a Unity 6 project with Input System and Unity UI installed.

## Verification

Verified in the connected Unity 6000.5.5f1 Editor: script compilation, prefab generation, title and gameplay camera renders, local movement/bounds after translating the root, jump/landing, replay, phase transitions and completion event. Movement verification explicitly stepped the runtime Update method because the unfocused Editor did not advance the Game view. Keyboard feel and scene-specific collision integration still require a focused Game view playthrough.
