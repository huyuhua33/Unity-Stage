---
name: omdb-architecture
description: 維護 Over My Dead Body Unity 專案的程式架構；在檢查或修改角色、技能、Manager、關卡流程、世界物件、程式目錄及資產參照時，依本專案的職責邊界進行實作與驗證。
---

# OMDB 架構維護

依使用者要求決定只讀檢查或實際修改；不因載入本 skill 自動重建關卡或搬移資產。以繁體中文說明結果。

## 確認目標

從工作目錄向上找到同時包含 `Assets/`、`ProjectSettings/ProjectVersion.txt`、`Docs/Architecture.md` 的專案。讀取實際 Unity 版本、`Packages/manifest.json`、`Docs/Architecture.md` 及本次相關的系統指南。檢查工作區狀態並保留使用者現有變更。

本 skill 的可維護來源位於專案 `Tools/Skills/omdb-architecture/`。若使用安裝副本且要更新 skill，先更新專案來源，再同步安裝副本。

## 職責與狀態所有權

- `SceneFlowManager` 管場景載入；`LevelProgressController` 管檢查點、重生、重玩與完成；`Day3Route` 管第三關房間及房間物件重置。
- `Runner.prefab` 是角色元件組合。`CharacterAbilityController` 持有每個角色的技能與狀態；`DrunkStatusManager` 是指定角色的操作介面，不另存一份醉度。
- `PlatformerInput` 發布輸入；`PlatformerMotor` 負責正常物理移動。移動技能透過 `TryAcquireMotion`／`ReleaseMotion` 協調控制權；完成、中斷、停用與重生都需釋放暫態控制。
- `SkillDefinition`、`SkillActionDefinition`、`MechanicDefinition`、`CharacterLoadout` 保存共用定義；計時器與執行狀態放在每個角色的 `SkillExecution`／`CharacterMechanic`。
- `LevelWorldState` 綁定觀察者；`WorldStageObject` 回應角色發布的世界狀態。HUD、動畫與 FX 讀取狀態或接收事件。
- `CharacterDebugFlight` 是關卡控制器組合的普通 C# 物件，負責飛行及安全恢復物理；既有 Inspector 參數由關卡控制器保存。
- 共用程式依責任放入 `Characters`、`Levels`、`World`、`Cameras`、`Flow`、`Presentation`；關卡專有程式放 `Stages`。`Debug`／`Compatibility` 保存除錯／相容元件；Editor 程式位於 `Assets/Scripts/Editor/`。

依需求擴充既有元件或抽象類別。新增 Manager 時交代管理範圍、狀態所有權、生命週期與使用者；全局服務只承擔實際需要的全局責任。

## 保留各關卡政策

各關共用 Runner 與角色控制器，並在場景選用自己的 Loadout。共用機制定義可以由各關個別的資產提供參數。Day2 的 `Day2Loadout` 使用 `Day2DrunkGrade.asset`，持酒上限為 1 瓶，放屁消耗後可立即拾取下一瓶。D1／D2 的世界依最後一次醉度變更延遲切換。Day3 的 `Day3Loadout` 維持獨立持酒、身體放置／收回及逐筆排程。修改前查 `Docs/LevelCharacters.md` 與對應關卡指南。

一般玩法的 Runner 使用單跳。第二段及後續向上推進由 K 消耗酒量的放屁技能提供，普通空中跳只由暫停選單的 `Unlimited Jumps` 開啟。新增場景或重建 Loadout 時保留單跳預設，並以實際場景設定核對。角色數值及路線規則見 `Docs/LevelCharacters.md`。

## 序列化結構與相依性

使用 Unity `AssetDatabase.MoveAsset` 搬移資產並保留 `.meta` GUID。更名 MonoBehaviour 時保留 GUID，評估 `MovedFrom`；更名序列化欄位時評估 `FormerlySerializedAs`。檢查 Prefab override、建構器、可執行驗證腳本及 UnityEvent 的目標、方法、型別名稱。

目前共用名稱為 `LevelProgressController`、`LevelTrigger`、`ShuttlePlatform2D`；舊名稱只保留於遷移中繼資料與歷史快照。保留 `verification/**/before/` 的歷史內容。

改變 `.asmdef` 前先確認 DOTween C# 模組、預設 plugin assembly 與持久化事件的組件名稱。單純目錄搬移不需要同時改變組件或命名空間。共用拾取物 `World/Pickups/Day3Bottle.cs` 仍呼叫第三關的 `Day3Sfx`，是已知相依例外；不要假設目前 World 已完全獨立。

## 驗證

先執行本 skill 的唯讀檢查；`<skill-dir>` 為目前載入的 skill 目錄：

```powershell
python <skill-dir>/scripts/check_architecture.py --project . --strict --json
```

檢查涵蓋程式分類、過時型別、直接 Editor 依賴、共用程式對關卡的依賴、GUID 與可辨識的腳本參照。靜態掃描不能代替 Unity 編譯或遊玩驗證。合法架構演進時，同步更新規則與文件，不為通過檢查而回復使用者指定的設計。

實際改動 C# 時在目標專案編譯，依變更選取技能／角色、關卡進度／飛行、第三關機制或場景接線驗證。命令與限制見 [references/verification.md](references/verification.md)。只讀檢查不需要自行啟動 Play Mode。完成後回報變更、驗證、未涵蓋範圍及 Editor 恢復狀態。
