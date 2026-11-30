# Over My Dead Body · Unity 試玩

管理者與物件分工見 [Manager／OOP 架構](Docs/Architecture.md)；程式與資產位置見 [專案目錄](Docs/ProjectStructure.md)；技能設定與擴充見 [角色技能與機制](Docs/CharacterAbilities.md)。

維護架構時可使用已安裝的 `$omdb-architecture`，其可維護來源在 [專案架構 Skill](Tools/Skills/omdb-architecture/SKILL.md)。終端機可執行 `python Tools/Skills/omdb-architecture/scripts/check_architecture.py --project . --strict` 進行唯讀檢查；實際程式變更仍需 Unity 編譯與相關行為驗證。

所有場景已統一使用 Day3 衍生的 `RoomCameraController`：相鄰房間平移、重生直接切換，開場與單房間場景使用固定構圖。設定方式見 [共用相機系統](Docs/CameraSystem.md)。

正常玩法是單跳，空中按 K 消耗一份酒量放屁，可接上第二段上升。空中補酒後可以立即再按 K。普通空中跳由暫停選單的 **Unlimited Jumps** 開啟，預設關閉。各關的技能、醉度與世界變化規則見 [角色數值與設定](Docs/LevelCharacters.md)。

共用主角已加入觸電與踩碎玻璃死亡動畫，使用匯入的原始八格素材。受傷時中斷技能並播放對應動畫，再回到最近檢查點。按 R 可立即回到檢查點。接線與動畫設定見 [主角受傷狀態](Docs/CharacterHazards.md)。

用 Unity 6000.5.5f1 開啟 `Unity Stage`。一般按 Play 會播放目前開啟的場景。用 **Over My Dead Body > Stages > Play Full Game** 可從開場開始，標題出現後按任意鍵或點擊進入第一關（`Day1`）。各關出口會在地圖播放主角沿道路移動的動畫，再載入下一關。第三關倉庫在 3-10 結束，第四關工廠從 3-11 到 3-20。Build Profiles 順序為 `Opening` → `Day1` → `Day2` → `Day3` → `Day4`。

要直接測試某一關，開啟 **Over My Dead Body > Stages > Stage Launcher**，按對應的 **Play** 即可，播放中也能切關。Game 視窗取得焦點後，Editor／Development Build 可按 **F1 開場、F2 D1、F3 D2、F4 D3、F5 D4**。也可以勾選 Launcher 的 **Normal Play starts from Intro**，讓一般 Play 從開場開始。**Open** 可開啟場景進行編輯。若重建關卡，執行 **Stages > Repair Scene Links** 可重新接好出口並整理 Build Profiles。

| 操作 | 行為 |
| --- | --- |
| A／D 或 ←／→ | 左右移動 |
| 空白鍵、W 或 ↑ | 地面單跳 |
| K | 消耗一份酒量並放屁向上推進 |
| R | 回到最新登記的檢查點 |
| X | 立即重開目前關卡，重置本輪進度 |
| F1～F5 | Editor／Development Build 可跳到開場及 Day1～Day4 |

## 第一關 · 夜間辦公室

第一關地圖資產與維護方式見 [Stage One map guide](Docs/StageOne.md)。更新版前景圖缺少的七處地板已獨立整理到 `Assets/Art/StageOne/Terrain/OfficeSurfaces.png`，場景中的圖面與原有碰撞保持對齊。

在 Game 視窗按 **G** 切換無敵飛行。用 WASD 或方向鍵穿越地形，按住 Shift 加速。飛過檢查點會登記重生位置，傷害與出口在飛行中停用。在空曠處再按 G 恢復正常移動，或按 R 回到已登記的檢查點並退出飛行。

跳過碎玻璃，踩紙箱到通風口，再經服務走廊或密道前往樓梯。輸送帶向左推，燈管閃爍後墜落，轉椅會來回滑動。搭乘移動平台跨過斷裂樓梯，走進電梯即可完成。碰到危險物件會回到最近的檢查點。

紙箱第一次踩到後約 0.18 秒就會碎成四片；跳開也不會取消，直到死亡或重玩才恢復。樓梯2踩到後約 0.25 秒崩落，破碎動畫為 24 fps；約三秒後在原位置空出時恢復。

第一關美術已同步 Google Drive 2026-11-12～13 的更新。燈管墜落前預警 0.8 秒，與對應中景光源一起閃爍；掉落後該處熄燈，另一處燈光保持亮著。輸送帶向左推力為 4.25 單位／秒，角色往右走時約為 1.75 單位／秒（一般地面為 6）；轉椅與碰撞範圍一起放大為原本的 1.6 倍。沒有新增黑色透明遮罩。

| 要修改的內容 | 在哪裡改 |
| --- | --- |
| 地形的位置與碰撞 | `01 - Night Office > Terrain Sections (40 px Grid)`。移動整個地形物件可同時移動圖面與碰撞。原圖每 40 像素是 0.625 Unity 單位 |
| 平台、樓梯、紙箱與輸送帶 | `Prefabs/StageOne` 中的 `Moving Platform`、`Lower Stair`、`Upper Stair`、`Falling Stair`、`Carton` 與 `Conveyor` 可拖入場景使用。場景中的實例位於 `Gameplay Objects` |
| 移動平台、輸送帶與轉椅 | 移動物件設定起點，調整 `Platform Surface 2D > Travel`、`Seconds Per Leg` 和 `Dwell Seconds` 設定終點與時間。輸送帶速度與方向由 `Belt Speed` 設定 |
| 紙箱、通風口、斷梯和燈管 | `Stage Breakaway > Warning Seconds` 控制預警時間，`Restore Seconds` 控制恢復時間。`Stage Falling Light` 可調觸發距離、預警時間與落下距離 |
| 檢查點與電梯出口 | `Stage Flow` 下的物件。移動檢查點會一起移動觸發區和重生位置 |

`Over My Dead Body > Stage One > Verify Feedback In Play Mode` 可在第一關 Play 模式執行踩箱、斷梯、輸送帶接觸與燈光重置檢查。它會移動角色並建立暫時測試物件；測試後停止 Play 模式即可回到已儲存場景。驗證結果與截圖位於 `verification/stage-one-update-20261114`。

## 第二關 · 夜歸街道（Day2）

開啟 `Assets/Scenes/Day2.unity` 即可遊玩。八個街道區段使用 `Assets/Import/第二關` 的背景、地形、橋、推車與通電障礙動畫，全部整理為 Prefab 並沿用共用相機。碰到啤酒或按 E 提高醉度，K 消耗一階醉度放屁，世界在最後一次醉度改變後 0.8 秒切換。搭推車、跳過電線並抵達右側巷口。完整操作、規則與編輯方式見 [Day2 關卡指南](Docs/Day2.md)。

## 第三、四關 · 倉庫與工廠

在標題的 **Level Map** 選 Warehouse 或 Factory，或在 Unity 開啟 `Day3.unity` 或 `Day4.unity`。碰酒瓶後按 J 留下可站立、壓感應區與擋光束的身體，並返回最後一瓶酒。清醒時 J 收回身體，K 消耗一瓶酒放屁。酒量變化各自排入 0.8 秒的世界切換佇列。操作、影片配置差異、Prefab 編輯與驗證見 [Day3 關卡指南](Docs/Day3.md)。

## 跳躍練習

在 Stage Launcher 關閉 **Normal Play starts from Intro**，開啟 `JumpPractice.unity` 後按 Play 可單獨練習跑跳。

第一個缺口可單跳跨越。第二個高台可從下方穿過，先按 E 喝酒，接近起跳最高點時按 K 再向上推進。穿過右側出口會顯示完成提示，掉入缺口會回到起點。

## 在 Unity 裡修改

| 要修改的內容 | 在哪裡改 |
| --- | --- |
| 開場、標題到關卡的路徑 | `Opening` 中的 `IntroStage` 透過 **On Gameplay** 呼叫 `SceneFlowManager.LoadGameplay`。Manager 的 **Gameplay Scene** 填 Build Profiles 中已啟用的場景路徑 |
| 關卡間的路徑 | Day1～Day3 的 `LevelProgressController > On Completed` 呼叫場景內的 `SceneFlowManager.LoadGameplay`，播放地圖動畫後載入下一關。Day4 保留最終完成畫面 |
| 直接跳關與預設起始場景 | **Over My Dead Body > Stages > Stage Launcher**，或播放時按 F1～F5。場景路徑集中於 `GameStages.cs` |
| 按鍵與輸入事件 | `Assets/Settings/InputSystem_Actions.inputactions` 的 `Player` action map。Runner 上的 `PlayerInput` 把 Move、Jump、Restart 交給 `PlatformerInput` |
| 移速、跳高、輸入緩衝 | `Prefabs/Runner.prefab` 的 `PlatformerMotor`，以及同物件的 `Rigidbody2D > Gravity Scale`。放屁速度在 `CharacterAbilityController` |
| 角色姿勢與跑步影格 | `Animation/Runner.controller` 和同資料夾的三個 clips。Visual 上的 `RunnerAnimator` 將速度與接地狀態送給 Animator。Idle 和 Air 各取一張既有跑步圖當姿勢 |
| 平台位置與碰撞 | `JumpPractice > Platforms`。各平台以 `BoxCollider2D` 定義碰撞，調整大小時也要同步縮放其 Body、Top Edge 和 Bottom Edge；高台另有 `PlatformEffector2D` |
| 出生點、重生與出口 | 移動 `Spawn Point` 或調整 `Practice Room Manager > Fall Limit`。Manager 監聽 Restart，`Exit Goal` 則透過 **On Reached** 顯示完成提示 |

使用的 skills 為 `router`、`find-skills`、`unity-csharp-scripting`、`unity-input-system`、`unity-animation`、`unity-build-pipeline` 與 `platformer`。場景、Prefab、動畫與事件接線可直接在 Unity Editor 編輯。

## Interactive intro stage

To test the standalone prefab demo, turn off **Normal Play starts from Intro** in the Stage Launcher, open `Assets/Scenes/IntroDemo.unity`, and press Play. Click the Game view to give it keyboard focus. The full game starts from `Opening.unity`.

The reference is `Comp 1 (1) (1).mp4` (20 seconds, 24 fps). This prefab recreates the office zoom, dialogue typing, camera drift, closing bars, blackout, title pulse and seven-frame running character from the supplied source art. The title waits for input instead of using the movie's fixed timing. The gameplay office uses the available Scene 01 illustration; it differs from the wide office background in the movie. No soundtrack is included.

Dialogue uses 64-point text at the 1920×1080 reference size (previously 38), vertically centered in the dialogue panel. `ResponsiveBlinkFrame` reproduces the sampled 6.0–8.75 second blink sequence: close, reopen, close again, reopen slightly, then close completely. Its bars are sized from the current camera viewport every frame rather than fixed 1920×1080 dimensions, including after window resizing or moving/scaling the stage. Assign the presentation Canvas's World Camera or the component's Target Camera when integrating; otherwise it uses Camera.main, falling back to Canvas bounds if no camera exists. Disable Cover Camera Viewport to constrain the effect to the Canvas itself. Closure is editable as an AnimationCurve.

`Over My Dead Body > Update Dialogue and Blink` updates the existing generated prefab without rebuilding the rest of the stage. Play-mode verification in `PresentationVerification.Verify()` checks full blackout at 16:9, 4:3, 21:9 and portrait ratios, reference blink timings and transition resets. Rendered comparison images are saved under the workspace's `verification/presentation` folder.

## Controls

After the office intro, the title and prompt appear together immediately with the street lights on. The street background then swaps between `Scene 04.png` (lights off) and `Scene 05.png` (lights on). `Title.png` is shown only with the lit frame, so the lettering and both street lights flash together twice before staying lit. The prompt and runner remain visible through the flicker.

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
