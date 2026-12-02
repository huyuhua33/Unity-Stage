# CLAUDE.md

This file guides Claude Code when working in this repository.

## 先讀企劃書（必做）

動手寫程式、改關卡、改數值、寫文件之前，先讀 `Docs/企劃/`：

1. `Docs/企劃/README.md`：總覽、怎麼讀、資料打架時聽誰的、用詞。
2. `Docs/企劃/主角.md`：能力、數值、按鍵。
3. `Docs/企劃/關卡世界.md`：房間、醉與醒的世界、機關、設計原則。
4. 跟手上工作有關的那一天：`第一天.md`、`第二天.md`、`第三天.md`、`第四天.md`。

規則：

- 標【已定】的照做。標【待決定】的不要自己選一個做下去，先問使用者。
- 做的東西改變了規則、數值、關卡或機關，同一次工作裡把對應的企劃書一起改掉，並更新 README 的「最後整理」日期。
- 設計或改關卡之前，逐條對照 `Docs/企劃/關卡世界.md` 第九節「設計原則」，特別是「難度曲線」：一天分四段，難度一路往上；舊機關放前兩段，新機關放後兩段。
- 企劃書要讓不寫程式的人看得懂：用條列、短句、少用表格，數字後面附單位。遊戲內文字和企劃書用繁體中文。
- 這份 CLAUDE.md 下面「Project／Layout／Architecture notes」講的 `Assets/OverMyDeadBody/…` 路徑和 MCP 外掛已經過期（資料夾早就攤平到 `Assets/Scripts`、`Assets/Scenes`、`Assets/Prefabs`、`Assets/Settings`）。路徑以實際專案為準。

## Project

Unity 6 (`6000.5.5f1`) 2D URP project. The main content is **Over My Dead Body** (`Assets/OverMyDeadBody/`): an interactive intro stage — office zoom-in, typed dialogue, iris close, title screen with flickering street lights, then a short walk/jump segment ending at an exit. Dialogue text is Traditional Chinese.

- Demo scene: `Assets/OverMyDeadBody/Scenes/IntroDemo.unity` (open and press Play; click the Game view for keyboard focus).
- Reusable prefab: `Assets/OverMyDeadBody/Prefabs/OMDB_InteractiveIntro.prefab`.
- `Assets/Scenes/SampleScene.unity` is the only scene in Build Settings (template leftover).
- Detailed usage, controls and integration notes: `Assets/OverMyDeadBody/README.md`.

## Layout

| Path | Purpose |
| --- | --- |
| `Assets/OverMyDeadBody/Runtime/IntroStage.cs` | Whole stage state machine (`Intro → Title → Play → Complete`) in one `MonoBehaviour`. Drives sprites, dialogue typing, camera drift, iris bars, fade, and a kinematic runner. |
| `Assets/OverMyDeadBody/Runtime/TitleStreetLights.cs` | `MaskableGraphic` that procedurally meshes warm lamp glows; visible only in the Title phase. |
| `Assets/OverMyDeadBody/Editor/IntroStageBuilder.cs` | Menu `Over My Dead Body/…`: builds the prefab + demo scene from source art, or adds street lights to an existing prefab. |
| `Assets/Intro 用圖片-…/Intro 用圖片/` | Source art: `Scene 01–05.png`, `run_1–7.png`, `Title.png`, `Dialog.png`, `Arrow.png`, `Press Any Key.png`. |
| `Assets/字體-…/字體/內海字體/` | Naikai font (`NaikaiFont-Regular.ttf`) used for dialogue. |
| `Assets/Plugins/NuGet/` | DLLs for the Unity MCP plugin (`com.ivanmurzak.unity.mcp`). Do not edit. |

## Architecture notes

- Everything renders on a **world-space Canvas** (1920×1080 units, scale 0.01 → 19.2×10.8 world units). All positions in code are Canvas-local `anchoredPosition` values; no Rigidbody/colliders.
- The prefab contains no camera, EventSystem, audio or lighting. The demo uses an orthographic camera at `(0,0,-10)`, size `5.65`.
- Integration points: `onTitle` / `onGameplay` / `onExit` UnityEvents, and public methods `SetMove`, `Jump`, `Advance`, `SkipToTitle`, `BeginGameplay`, `Replay`, `Complete`. Set `keyboardControl = false` to drive externally.
- Input uses the **new Input System** directly (`Keyboard.current`, `Mouse.current`); `activeInputHandler` is Input System only.
- Intro timing is hardcoded in `IntroStage.Update` (shot cuts at 2.7s / 4.8s, iris from 6.4s, blackout from 7.8s, autoplay to title at 9.3s) and must stay in sync with `lineTimes`.
- The builder finds art by **file name** anywhere under `Assets/` (`Directory.GetFiles`), so keep those names unique. Re-running the build **overwrites** the generated prefab and demo scene — scene/prefab edits made by hand will be lost.

## Conventions

- Namespace `OverMyDeadBody` (editor code in `OverMyDeadBody.Editor`).
- Code style is deliberately compact: many statements per line, short local names, no XML docs. Match it when editing these files.
- Prefer editing the C# and the builder over hand-editing `.prefab`/`.unity` YAML.

## Git / assets

- Binary assets (png, ttf, docx, dll, etc.) are tracked with **Git LFS** — run `git lfs install` before cloning, or `git lfs pull` after.
- `.gitattributes` sets `merge=unityyamlmerge` for Unity YAML; configure UnityYAMLMerge (Smart Merge) locally to use it.
- `.zip` source archives are ignored; only the extracted folders are committed. `Library/`, `Temp/`, `Logs/`, `UserSettings/` are ignored.

## Tooling

- `com.ivanmurzak.unity.mcp` (from OpenUPM) exposes the open Editor over MCP; with the Editor running, Claude can compile, inspect scenes and invoke the builder menu through it.
- No automated tests yet (`com.unity.test-framework` is installed). Verify changes by playing `IntroDemo.unity`.
