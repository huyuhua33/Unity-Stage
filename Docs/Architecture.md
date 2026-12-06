# Manager 與 OOP 架構

專案以「管理者協調流程、元件執行行為、資產保存設定、執行物件保存狀態」分工。角色使用 Unity 元件組合；各關卡透過 Loadout 和場景設定取得不同玩法。

## 程式位置

```text
Assets/Scripts/
├─ Runtime/
│  ├─ Characters/       共用主角的輸入、移動、動畫、受傷
│  │  ├─ Abilities/     技能定義、機制定義、配置與執行狀態
│  │  └─ Effects/       角色特效、Profile、物件池
│  ├─ Levels/           共用關卡進度、檢查點、重生與完成
│  ├─ World/
│  │  ├─ Platforms/     移動平台、輸送帶、可崩落物件與介面
│  │  ├─ Pickups/       共用喝酒拾取物
│  │  ├─ State/         世界狀態接線與地形觀察者
│  │  └─ Triggers/      危險區、檢查點、出口
│  ├─ Cameras/          房間相機與關卡邊界介面
│  ├─ Flow/             場景載入與關卡識別
│  ├─ Presentation/     共用 HUD、畫面框與逐格播放
│  ├─ Debug/            關卡快捷鍵、角色飛行工作階段
│  ├─ Stages/           Opening、Day1、Day2、Day3、Practice、Sandbox
│  └─ Compatibility/    保留給既有外部資產的相容元件
└─ Editor/
   ├─ Abilities/        技能 Inspector、資產與 Prefab 建立工具
   ├─ Characters/       角色受傷動畫安裝工具
   ├─ Stages/           關卡建立器、匯入器與 Stage Launcher
   └─ Verification/     共用技能、輸入與關卡驗證指令
```

`Assets/Scenes`、`Prefabs`、`Art`、`Animation`、`Audio`、`Settings` 保留各自的資產用途。`Assets/Plugins` 保存第三方套件。來源素材位於 `Assets/Import` 與 `_Reference`；驗證與還原資料放在 `verification`。

## 管理邊界

| 概念 | 實際類別／物件 | 負責的工作 | 狀態歸屬 |
| --- | --- | --- | --- |
| 場景管理 | `SceneFlowManager` | 載入目標場景，避免競爭載入 | 目的地由場景設定；載入鎖為共用暫態 |
| 關卡選擇地圖 | `Level Selection Map.prefab`、`LevelSelectionMap`、`LevelMapLocation`、`LevelMapTravel` | Opening 的一般開始直接載入 Day1，開場與各關皆可按 M 選關。換關動畫先顯示前一關亮燈，主角出發時同時熄掉前一關並點亮下一關。途中隱藏地圖文字及按鈕 | Prefab 保存地圖、路線與各關的停靠點。地圖實例保存焦點、亮燈和行進狀態。跑步畫格沿用 `RunnerRun.anim` 並以 70% 速度播放，路線座標與 `Placement.csv` 共用左上角原點 |
| 關卡管理 | `LevelProgressController` | 檢查點、重生、完成事件 | 每個關卡中的角色實例 |
| 倉庫與工廠房間管理 | `Day3Route` | 房間切換、出生位置、重置物件、收集統計 | Day3、Day4 各自擁有房間清單及執行狀態 |
| 存檔點 | `LevelTrigger`／`CheckpointMarker` | 觸碰觸發區請求登記重生點；標記根據事件更新指示燈 | `LevelProgressController` 保存本輪的重生點；`Day3Route` 指定目前房間範圍與進房預設點 |
| 練習關卡管理 | `PracticeRoomManager` | 練習關卡重玩、完成顯示 | 練習場景實例 |
| 角色本體 | `Runner.prefab` | 組合角色元件與 Visual | 每個角色各自一份 |
| 技能與狀態管理 | `CharacterAbilityController` | 持有技能、機制、執行技能、醉度與世界狀態發布 | 每個角色各自一份 |
| 醉態操作入口 | `DrunkStatusManager` | 提供命名狀態、按鈕／UnityEvent 介面 | 讀寫指定角色的控制器，不建立第二份醉度 |
| 輸入轉換 | `PlatformerInput` | 將 Input Actions 轉為方向與事件 | 每個角色各自一份 |
| 鍵盤綁定 | `KeyboardBindings` | 讀寫鍵盤綁定覆寫、檢查衝突、通知選單和按鍵提示；沿用專案共用的 Input Actions | PlayerPrefs 保存玩家設定；`Game` 操作使用獨立 action map，暫停與對話可接收已連線裝置的輸入 |
| 移動控制 | `PlatformerMotor` | 跑、跳、地面偵測、平台速度與移動控制權 | 每個角色的物理狀態 |
| 世界接線 | `LevelWorldState` | 將關卡的地形觀察者綁定到角色 | 場景參照；角色仍持有世界階段來源 |
| 地形行為 | `WorldStageObject` | 依狀態顯示地形，實體重疊時延後出現 | 每個地形物件 |
| 相機管理 | `RoomCameraController` | 房間取景、平移、切鏡與邊界 | 每台相機各自一份 |
| 特效管理 | `CharacterAbilityFx`、`AbilityFxPool` | 接收角色事件、播放與重用特效 | 每個角色獨立物件池 |
| 玩家音效 FX | `CharacterAudioFx` | 共用 FX Profile 的跳躍、放屁、技能、死亡音效與 Mixer 路由 | 每個角色獨立的動作／死亡聲道；Runner 與開場角色 Prefab 共用設定 |
| 場景音效服務 | `Day3Sfx` | 第三關酒瓶、機關與收集音效；不再訂閱玩家跳躍／二段跳／落地 | 場景服務，目前有 active 實例入口 |
| 遊玩 HUD | `Gameplay HUD.prefab`、`GameplayHud`、`WorldStateFrame`、`DrunkMeter`、`DrunkScreenEffect` | 根元件提供場景的角色參照。細框反映世界狀態，醉意圖示、彩色邊框與暗化遮罩反映當前醉度 | 隨各場景載入和卸載。角色控制器持有醉度與上限，HUD 持有角色參照、顯示設定與 Sprite |
| 畫面亮度 | `GameBrightness` | 共用選單的場景／警示框線亮度滑桿、URP 曝光與設定保存；見 [畫面亮度](DisplaySettings.md) | 玩家偏好存於 PlayerPrefs；每個選單實例持有執行期間的 Volume／Profile；警示亮度由呈現元件共用 |
| 世界變化提示 | `WorldStateFeedback` | 驅動畫面外框顏色與可變地形輪廓 | 讀取角色狀態與地形實際顯示事件；只保存視覺暫態 |
| 背景音樂 | `Background Music.prefab`／`AudioSource` | 七個開場／遊玩場景共用音軌、音量與循環設定 | 每個場景一個有效音源，隨場景卸載；Editor 接線工具為 `LevelMusicInstaller`，見 [關卡音樂](Audio.md) |
| 敘事序列 | `NarrativePlayer`／`NarrativeSequence` | 場景內觸發、對話、等待與演出 cue；見 [觸發與對話](Narrative.md) | ScriptableObject 保存設定；播放器保存每次進度與角色控制權；觸發器保存本場景完成標記 |
| 對話與動畫呈現 | `DialogueView`／`NarrativeAnimationBridge` | TMP 固定字級分頁、逐字與分拍顯示，接 Animator／Timeline | 顯示暫態、場景動畫綁定與自己啟動的 Timeline |
| 關卡劇情 | `LevelNarrative`／`Day1Narrative`／`Day2Narrative`／`Day3Narrative` | 共用場景請求佇列。3-0 的劇情接收教學酒瓶的拾取事件，並在閃黑時呼叫身體控制器 | 劇情完成標記由場景持有，檢查點重生保留已完成台詞。可踩的殘像與酒瓶錨點仍由身體控制器管理 |
| 獨立劇情區域 | `LevelNarrativeTrigger` | 角色完整進入對話區後請求指定劇情，和機制觸發區分別調整 | 區域只保存本次接觸狀態；完成紀錄仍由 `LevelNarrative` 持有 |
| 角色演出與短台詞 | `NarrativeCharacterCues`／`NarrativeCaption` | 走路、驚嘆號、喝酒、真實技能與縮放；不鎖操作的碰撞提示 | 演出以移動權交接協調，取消時清理自己的技能與鏡頭；短台詞只保存顯示暫態 |
| 首次放屁教學 | `FirstDrinkTutorial` | 首次喝酒的聚焦、身體變化、用力、等待原按鍵與平台飛行引導 | 場景內演出暫態；醉度與放屁仍由角色持有，透過 `NarrativePlayer` 交接移動權；結束或中斷時還原重力、圖像及鏡頭 |
| 除錯飛行 | `CharacterDebugFlight` | 飛行移動、安全退出、暫時物理控制 | 由關卡控制器建立的單一角色工作階段 |

目前沒有獨立的全局 `GameManager` 或管理所有角色的 `CharacterManager`。現有職責由上表各自處理；新增全局系統時再依實際需求設定其生命週期。

- `LeaderboardRun` 持有本趟的輪次、計時與結算。從第一天起跑時計至第四天出口。從選關地圖進入時會另記所選關卡的時間。只有第四天出口開啟結算畫面。場景離開時保留已結算的時間，下一位玩家開始時清除。
- `LeaderboardClient` 是跨場景的同步服務。已取得同意的登記先進本機佇列，Google Sheets 確認後出列。
- `LeaderboardPanel` 由 `SimpleGameMenu` 建立，沿用共用 Canvas、字體及按鈕配色。第四天的既有完成事件從 `SceneFlowManager` 開啟結算。 [展場架設](Leaderboard.md)

## 角色的組合關係

```mermaid
flowchart TD
    Runner[Runner 角色實例] --> Input[PlatformerInput]
    Runner --> Motor[PlatformerMotor]
    Runner --> Actor[CharacterAbilityController]
    Runner --> Hurt[CharacterHazardResponse]
    Runner --> Visual[RunnerAnimator 與圖像]
    Loadout[CharacterLoadout 資產] --> Actor
    Actor --> Execution[SkillExecution / CharacterMechanic]
    Execution -->|取得與釋放移動權| Motor
    Actor -->|事件通知| Visual
    Actor -->|事件通知| UI[HUD / 特效 / 世界物件]
    Level[LevelProgressController] -->|重生位置與完成流程| Motor
    Level --> Flight[CharacterDebugFlight]
    Flight -->|暫時關閉正常移動與模擬| Motor
```

管理者的參照關係與 Unity Hierarchy 的父子關係不同。`LevelProgressController` 目前附加在關卡的 Runner 實例上；關卡事件參照場景 UI 與機關，不把這些場景參照寫進共用 Runner Prefab。

## 設定、狀態與多型

| 類型 | 責任 |
| --- | --- |
| `CharacterLoadout` | ScriptableObject；角色初始技能、機制與二段跳管理配置 |
| `SkillDefinition` | 抽象技能定義；穩定 ID、輸入名稱、啟動規則與執行物件建立 |
| `SkillActionDefinition` | 抽象動作定義；丟、衝、升天等可組合行為 |
| `MechanicDefinition` | 抽象機制定義；建立每個角色自己的規則執行物件 |
| `SkillExecution` | 一次技能執行的進度、Tick 與 Dispose 清理 |
| `CharacterMechanic` | 每個角色的計時器、剩餘次數、事件訂閱與重置 |
| `IPlatformSurface` | 提供支撐表面的速度，讓角色能被不同平台承載 |
| `ILevelBounds` | 提供邊界限制，供相機及除錯飛行協作 |

資產保存可共用的設定；計時器、醉度與執行進度保留在角色或執行物件中。控制器透過 `CreateExecution`／`CreateRuntime` 使用不同實作，新增技能時延伸既有抽象類別。

## 各場景的角色配置

| 場景 | Loadout | 主要差異 |
| --- | --- | --- |
| Day1 | `RunnerLoadout` | 單跳、K 消耗醉度放屁、延遲世界 |
| Day2 | `Day2Loadout` | 單跳、K 消耗酒量放屁、持酒上限 1 瓶 |
| Day3、Day4 | `Day3Loadout` | 單跳、持酒上限 1 瓶、J 留身體／收回、K 放屁、排程 0.8 秒世界變化 |
| JumpPractice | `RunnerLoadout` | 共用角色與跳躍練習 |
| SkillSandbox | `WebPuzzleLoadout` | 單跳與分階技能試驗配置 |

新增關卡時沿用 Runner Prefab，在場景實例的 `CharacterAbilityController.Initial Loadout` 指定該關的配置。有獨立上限或計時規則時，在該關的 Loadout 參照自己的機制資產。Day2 的持酒上限由 `Day2DrunkGrade.asset` 管理，重建器沿用已儲存的值。 [各關角色設定](LevelCharacters.md)

D1／D2 使用 K 消耗醉度放屁，不掛載 J 醉影；正式關卡的醉影開放於 Day3 與 Day4。Day1／Day2 立即收集酒並增加角色醉度，世界倒數與地形防夾不阻擋收集；K 可立即消耗醉度放屁，在空中也可連續使用。共用世界僅控制視覺與地圖，在最後一次醉度變更 0.8 秒後跟隨最新值，外框切換脈衝 0.15 秒內淡出。Day3、Day4 共用留身體與變化佇列；身體返回保留倒數，死亡與房間切換重置狀態。試驗場的分階技能配置獨立於正式關卡。

## 本次整理與後續維護

新 HUD 元件可訂閱 `GameplayHud.CharacterChanged`，啟用時先讀目前的 `Character`，停用時解除訂閱。依用途向該角色讀取醉度與上限，或已提交的世界階段與待處理狀態。 [共用 HUD 接線](WorldStates.md)

| 舊名稱 | 目前名稱／位置 |
| --- | --- |
| `StageOneProgress` | `Levels/LevelProgressController.cs` |
| `StageOneZone` | `World/Triggers/LevelTrigger.cs` |
| `Day3Shuttle` | `World/Platforms/ShuttlePlatform2D.cs` |
| `Assets/Editor/Day3Importer.cs` | `Assets/Scripts/Editor/Stages/Day3Importer.cs` |

三個更名類別保留原腳本 GUID，並加入 `MovedFrom`。序列化欄位、事件方法名稱、命名空間與組件名稱保留；目前建構器及驗證輔助腳本使用新名稱。Day2 的四個重生事件目標型別名稱已遷移，方法仍為 `ResetShuttle`。

`CharacterDebugFlight` 負責移動、安全退出與沿飛行路徑查詢碰到的觸發區。`LevelProgressController` 先通知 `Day3Route` 依飛行位置更新房間和預設存檔點，再透過 `LevelTrigger` 登記目前房間內飛過的檢查點。按 R 重生時恢復物理。全關重開由遊戲選單重新載入場景。

本次保留既有第三方套件的編譯方式。加入 `.asmdef` 前，需先處理 DOTween C# 整合模組與預設 plugin assembly 的依賴，再檢查 UnityEvent 的組件名稱。

目前驗證與整理前快照位於 `verification/project-organization/`。較早的 `verification/**/before/` 為歷史證據，保留當時的檔名與路徑。

其他操作說明見 [專案目錄](ProjectStructure.md)、[共用主角](Player.md)、[角色技能](CharacterAbilities.md)、[世界狀態](WorldStates.md)、[第三關](Day3.md)。

## 架構維護 Skill

`$omdb-architecture` 已安裝到 Codex 的使用者技能目錄。專案內的可維護來源為 [Tools/Skills/omdb-architecture/SKILL.md](../Tools/Skills/omdb-architecture/SKILL.md)，包含職責規範、關卡差異、序列化遷移注意事項與相關驗證入口。

可使用「使用 `$omdb-architecture` 檢查本專案架構，列出問題與建議」來啟用檢查。若需要實作，再在請求中指定要修改的範圍。

```powershell
python Tools/Skills/omdb-architecture/scripts/check_architecture.py --project . --strict --json
```

檢查程式只讀取檔案，涵蓋核心系統定義、程式分類、舊型別、Editor 依賴、關卡耦合、GUID 與腳本參照。`Autopilot` 的 D3 驗證路線直接讀取房間、感應區、鐵捲門和巡邏者狀態，並使用玩家的輸入元件操作角色。`Day3Bottle` 對 `Day3Sfx` 的既有相依例外會列在結果中。靜態通過仍需搭配 Unity 編譯與實際行為驗證。

展場房間工具以 Day1／Day2 的相機區段和 Day3～Day5 的 Day3Route 取得相鄰房間。示範重播讀取 Resources/RoomGhosts 的成功通關取樣，在獨立的 SpriteRenderer 上播放，不註冊遊戲碰撞或驅動主角輸入。

`ExhibitionRoomHud` 依房間累計實際死亡，並持續顯示目前房間的提示。第 5 次顯示過關幻影按鍵，第 10 次提示玩家可開啟簡單模式。第 20 次透過 `ExhibitionTimer` 開啟簡單模式，與手動切換共用 `EasyModeSupplies` 的入口。

`ExhibitionTimer` 監聽當天主角的 `LevelProgressController.Completed`，在場景切換或結算前關閉簡單模式。直接跳到別天或回標題也會關閉；同一天重載場景時保留設定。

補給工具讀取第二天的相機房間與存點，第三至第五天則讀取 `Day3Route` 與房間存點，並使用各關原有的酒瓶預製件。第二、三天的首瓶教學完成條件仍由各自的敘事元件負責。

簡單模式向 `CharacterAbilityController` 設定額外持酒容量，由各天原有的醉度機制限制拾取與消耗。`WorldStateFeedback` 繪製未啟用地板的淡線，地形碰撞仍由 `WorldStageObject` 切換。
