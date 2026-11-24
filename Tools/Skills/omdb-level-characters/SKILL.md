---
name: omdb-level-characters
description: 查詢、核對或更新 Over My Dead Body Unity 專案的各關角色數值與設定。適用於 Docs/LevelCharacters.md 和 AGENTS.md 裡的主角跑跳、醉度、技能、出生與重生、NPC、酒瓶和房間配置。
---

# OMDB 各關角色設定

從目前工作目錄向上找同時包含 `Assets/`、`ProjectSettings/ProjectVersion.txt` 和 `Docs/LevelCharacters.md` 的 Unity 根目錄。讀取該文件及根目錄的 `AGENTS.md`。本技能的可維護來源位於專案的 `Tools/Skills/omdb-level-characters/`。

## 查詢與更新

- 查詢時讀取相關表格與來源。使用者問「目前」或指定要核對時，查實際資產，再回覆有效數值、單位與檔案位置。遇到文件與資產有出入時，以目前工作區已儲存的資產和執行程式為準。
- 要求更新、同步或記錄時，修改 `Docs/LevelCharacters.md` 的相關段落。保留未受影響的內容與來源連結。更新查核日期時，說明本次核對範圍，讓讀者知道哪些項目已重查。已確認的現況與規劃中的調整要明確標示。
- `AGENTS.md` 保留技能入口、查核方式與簡短的跨關卡摘要。摘要有變動時一併更新，詳細數值與房間清單集中在 `Docs/LevelCharacters.md`。
- 更新文件時只改文件。使用者也要求調整遊戲時，先按 `omdb-architecture` 的專案分工完成指定變更，再把有效設定同步到角色文件。

## 查核來源

| 範圍 | 查核位置與方法 |
| --- | --- |
| 共用主角 | `Assets/Prefabs/Runner.prefab` 的 Rigidbody2D、Collider、`PlatformerMotor`、`CharacterAbilityController` 和 Visual。用 `.meta` GUID 與 prefab instance 的 target fileID 解析 `Assets/Scenes/*.unity` 的個別欄位覆寫。未序列化的欄位查 C# 初始值。 |
| 技能與醉度 | 跟隨場景實例的 `initialLoadout` 到 `Assets/Settings/CharacterAbilities`、`Day2` 或 `Day3`。檢查實際掛載的 skills 和 mechanics，搭配 `manageAirJump` 和 `CharacterAbilityController.ApplyLoadout` 判斷預設二段跳。從 `InputSystem_Actions.inputactions` 的 Player map 查按鍵，再查技能程式是否處理該 action。 |
| 出生與重生 | 分開查 Runner 的場景位置、`LevelProgressController.start`、各 `LevelTrigger.spawn` 及 `fallLimit`。若位置來自巢狀 prefab，套用父節點變換再記世界座標。開場／IntroDemo 的 Canvas 角色讀 `OMDB_InteractiveIntro.prefab` 與 `IntroStage`。 |
| Day1、Day2 | 沿場景的 `Night Office`／`Night Street` Prefab 追到實際使用的巢狀物件與場景 overrides，再核對檢查點、酒瓶和 NPC。Day2 的 `Layout.json` 可對照設計，房間表的酒瓶數從場景使用的房間實例統計。 |
| Day3 | 從 `Day3.unity` 的 `Day3Route.rooms` 依序解析 `data`、`spawn`，取使用中的 `ReferenceRooms` Prefab 與 scene overrides。查 `Day3Room.id`、`roomName`、出生點本地座標，統計 `Day3AnchorBottle`、`Day3Patrol`、`Day3Collectible`。用 `BottleLoop.asset` 和 `Day3LoopMechanicDefinition` 核對持酒上限、世界狀態及延遲，並查 `Day3BodyController`／`Day3Route` 的收回與重置流程。 |

優先讀目前場景與資產。舊指南、Web 原型、關卡產生器和 `verification/**/before/` 可還原歷史背景。需要引用時，標明它們反映的版本。

## 完成前核對

確認每個變更的欄位、單位、座標空間與來源。改動房間清單時，核對列數、總計及場景參照，並確認 Markdown 連結可解析。若只能靜態核對，在回覆中說明尚未試玩的地方。以繁體中文維護文件與專案記憶。
