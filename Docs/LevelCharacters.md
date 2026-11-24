# 各關角色數值與設定

2026-11-24 依目前工作區已儲存的 Unity 6000.5.5f1 場景、Prefab、Loadout 與執行程式核對。座標與距離以 Unity 單位表示。開場走廊使用 Canvas 座標。正式流程為 Opening → Day1 → Day2 → Day3，跳躍練習與測試場列於文末。

這份快照包含當時尚未提交的遊戲設定。以 Git `95018bf` 為基準時，Day3 持酒上限為 1 瓶，暫停選單尚未加入 `Unlimited Jumps`。下文記錄的是同日工作區的 2 瓶設定與無限跳選項，個別分支的有效值可從該分支的資產及程式確認。 [Day3 醉度程式](../Assets/Scripts/Runtime/Stages/Day3/Day3LoopMechanicDefinition.cs) · [角色移動程式](../Assets/Scripts/Runtime/Characters/PlatformerMotor.cs)

## 各關主角速查

| 正式場景 | 主角與 Loadout | 跑速／地面起跳速度／重力倍率 | 角色初始位置 `(x, y)` | 主要設定 |
| --- | --- | --- | --- | --- |
| [Opening](../Assets/Scenes/Opening.unity) | `IntroStage` 的 Canvas 角色 | — | — | 開場與標題演出，開始後直接進入 Day1 |
| [Day1 夜間辦公室](../Assets/Scenes/Day1.unity) | Runner／`RunnerLoadout` | 5.78125／10.3125／3.185525 | (2.0618749, 1.585) | 清醒開始，醉度 0–3，單跳，E 增醉、K 放屁 |
| [Day2 夜歸街道](../Assets/Scenes/Day2.unity) | Runner／`Day2Loadout` | 5.78125／10.3125／3.185525 | (0.92, 2.45) | 清醒開始，醉度 0–2，單跳，碰酒或 E 增醉、K 放屁 |
| [Day3 醉影](../Assets/Scenes/Day3.unity) | Runner／`Day3Loadout` | 5.78125／10.3125／3.185525 | (0.9375, 5.77) | 0–2 瓶，單跳，J 留身體／收回、K 放屁 |

三關的 Runner 場景實例共用下列跑跳與物理設定。Day2 將主角的繪製順序覆寫為 50，Day1、Day3 沿用 Prefab 的 15。表中的「角色初始位置」是場景儲存的 Runner 位置，R 重玩的返回點由關卡控制器的 `start` 參照決定。 [Runner Prefab](../Assets/Prefabs/Runner.prefab) · [關卡進度程式](../Assets/Scripts/Runtime/Levels/LevelProgressController.cs)

## 共用 Runner 數值

| 項目 | 目前設定 |
| --- | --- |
| 基礎跑速／地面加速度／空中加速度 | 5.78125 單位／秒；50／29.6875 單位／秒² |
| 滑面加速度／無輸入空中減速比例／空中超速減速度 | 6.5625 單位／秒²；0.35；7.8125 單位／秒² |
| 地面起跳／空中跳速度欄位 | 10.3125／11.5 單位／秒。空中跳需啟用二段跳機制或選單的無限跳 |
| 離地後仍可起跳／跳躍輸入緩衝 | 0.1／0.12 秒 |
| 跳躍重力 | 按住跳躍且垂直速率小於 1.71875 時減去 0.5 倍基礎重力；起跳上升途中放開時加上 1.4 倍；下落時額外加上 0.5 倍 |
| 基礎重力／下落速度上限 | Rigidbody2D 重力倍率 3.185525，乘專案重力 −9.81，約 −31.25 單位／秒²；Motor 在物理步進前以 14.84375 單位／秒限制下落 |
| Rigidbody2D／碰撞盒 | Dynamic，質量 1，鎖定 Z 旋轉，連續碰撞。BoxCollider2D 為 0.6075 × 1.045，偏移 (0, −0.1775)，圓角 0.04，物理材質摩擦與彈性皆為 0 |
| K 放屁 | 成功消耗 1 階醉度或 1 瓶、且移動權空閒時，垂直速度至少提高到 8.75 單位／秒，保留既有水平速度與較高的上升速度。空中可再次使用，耗盡後停止觸發。放屁動畫約 0.69 秒 |
| 受傷／重生 | 普通危險接觸直接進入重生流程；觸電動畫約 0.88 秒，碎玻璃死亡動畫 1.49 秒，跌落停頓 0.85 秒。重生回檢查點並清除醉度、進行中的技能與世界切換 |
| 主角畫面 | `Visual` 縮放 0.35，垂直偏移 0.067。以移動、接地、跳落、喝酒、放屁及受傷狀態切換動畫 |

移動為 A／D、左右方向鍵或手把左搖桿。跳躍為 Space、W、↑ 或手把南鍵。E／J／K 分別綁定 `Drink`／`Shadow`／`Sober`，手把分別使用方向鍵上／右肩鍵／方向鍵下。三個正式關卡使用 R 重玩，除錯飛行以 G 切換，速度為 20，按住 Shift 加速至 36。 [輸入資產](../Assets/Settings/InputSystem_Actions.inputactions) · [移動程式](../Assets/Scripts/Runtime/Characters/PlatformerMotor.cs) · [技能控制器](../Assets/Scripts/Runtime/Characters/Abilities/CharacterAbilityController.cs) · [受傷與動畫](CharacterHazards.md)

## Day1 · 夜間辦公室

- `RunnerLoadout` 裝有 `DrunkGrade` 與 `DelayedWorld`。本關 0 瓶實體酒，E 可手動增加醉度。每次醉度變更立即生效，世界在最後一次變更後 0.8 秒跟進。密道由角色接觸揭開、離開後隱藏。 [RunnerLoadout](../Assets/Settings/CharacterAbilities/RunnerLoadout.asset) · [醉度資產](../Assets/Settings/CharacterAbilities/DrunkGrade.asset) · [Day1 地圖](Day1.md)
- R 回到 `Start` (0.28062487, 1.390625)。往後三個檢查點依序為 Office (21.328125, 1.390625)、Service (41.28125, 5.765625)、Stairwell (63, 1.390625)。低於世界座標 y = −1 觸發跌落。危險包括碎玻璃、墜落燈管及轉椅，電梯出口進入 Day2。 [Day1 場景](../Assets/Scenes/Day1.unity) · [Night Office Prefab](../Assets/Prefabs/Day1/Assemblies/Night%20Office.prefab)
- 密道的打牌 NPC 於密道揭開後顯示。接近範圍為 4 × 1.8，中心在本地 (0, 0.75)。打牌循環每格 0.18 秒，逃跑每格 0.08 秒，播完隱藏。密道內另有獨立對話觸發區。 [打牌 NPC Prefab](../Assets/Prefabs/NPCs/Tunnel%20Card%20Players.prefab) · [敘事接線](Narrative.md)

## Day2 · 夜歸街道

- `Day2Loadout` 使用兩階醉度。碰到啤酒立即增加 1 階，滿額時保留原地的酒。最後一次醉度變更後 0.8 秒更新世界。世界階段 0 使用清醒路面，階段 1、2 共用酒醉路面與橋。死亡重生或 R 重玩會還原 18 瓶酒；R 回到 `Start` (1.25, 2.02)。低於世界座標 y = −3 觸發跌落。 [Day2Loadout](../Assets/Settings/Day2/Day2Loadout.asset) · [醉度資產](../Assets/Settings/Day2/Day2DrunkGrade.asset) · [Day2 場景](../Assets/Scenes/Day2.unity)
- 第一次碰 `Beer 01` 會進入放屁教學。鏡頭聚焦 0.65 秒、角色變化 1.1 秒、用力演出 1.8 秒，之後等待新按一次 K。沿用正常的酒瓶消耗與放屁，暫時調整重力和水平移動，引導角色落到 `Training Left`，落腳餘量 0.9 單位，鏡頭拉回 0.65 秒。 [Day2 場景](../Assets/Scenes/Day2.unity) · [教學程式](../Assets/Scripts/Runtime/Presentation/Animation/FirstDrinkTutorial.cs)
- 第 5 段醉漢的接觸區為 0.7 × 1.72，會跟隨醉步移動。以放置位置為基準，範圍約為左 1.1 至右 1.05 單位，20 秒一輪。第 8 段阿彌陀佛姐在原點向右 3.75 單位內騎車折返，場景接觸區為 0.8 × 1.7；泡泡顯示 2 秒、停 3 秒，出現與消失各淡化 0.15 秒。兩位 NPC 都以觸發區讓角色重生，並顯示短台詞。 [Day2 關卡指南](Day2.md) · [Day2 場景](../Assets/Scenes/Day2.unity)

| 區段 | 啤酒 | 檢查點 `(x, y)` | 角色相關配置 |
| --- | ---: | --- | --- |
| 1 | 2 | (1.25, 2.02) 起始重生點 | 第一瓶教學、左側高台 |
| 2 | 2 | (20.5, 2.02) | 西側推車、高櫃 |
| 3 | 3 | (40.5, 2.02) | 醉態抬高路面、長電線 |
| 4 | 1 | (60.5, 2.02) | 移位的醉態橋、推車 |
| 5 | 2 | (80.5, 2.02) | 醉漢、降低的醉態路面 |
| 6 | 2 | (100.5, 2.02) | 短電線、街尾高台 |
| 7 | 2 | (120.5, 2.02) | 推車、兩條高處短電線 |
| 8 | 4 | (140.5, 2.02) | 阿彌陀佛姐、終點高櫃與 Day3 出口 |

酒瓶數與檢查點取自場景使用的八個巢狀房間 Prefab。 [Night Street 組合](../Assets/Prefabs/Day2/Assemblies/Night%20Street.prefab) · [Day2 房間 Prefab](../Assets/Prefabs/Day2/Rooms)

## Day3 · 醉影

- 每個房間進入時從 0 瓶開始，碰到酒瓶即拾取並記住返回位置，最多 2 瓶。K 放屁和 J 留身體都先花最後撿到的一瓶；E 為共用輸入綁定，本關補充由碰酒瓶觸發。角色有酒即對應微醺世界，0 瓶對應清醒。每次酒量變更各自排入 0.8 秒的世界切換佇列。 [Day3Loadout](../Assets/Settings/Day3/Day3Loadout.asset) · [BottleLoop 資產](../Assets/Settings/Day3/BottleLoop.asset) · [佇列實作](../Assets/Scripts/Runtime/Stages/Day3/Day3LoopMechanicDefinition.cs)
- 有酒和對應錨點時按 J，在角色腳底上方 0.17 單位放置身體，再回到錨點上方 0.82 單位。身體的單向碰撞盒為 1.3125 × 0.34375，可站上、壓感應區、擋光束及擋巡邏者。清醒時 J 收回最後一具身體並返回其酒瓶；離開後走回對應空瓶也可收回該身體。兩種收回方式都保留待處理的世界切換及空瓶狀態。 [身體控制器](../Assets/Scripts/Runtime/Stages/Day3/Day3BodyController.cs) · [酒瓶錨點](../Assets/Scripts/Runtime/Stages/Day3/Day3AnchorBottle.cs) · [身體 Prefab](../Assets/Prefabs/Day3/Body%20Platform.prefab)
- 換房清除持酒、身體與世界排程，保留已喝過的空瓶。死亡回當前房間檢查點並恢復酒瓶，R 回 3-1。巡邏者跑速為 1.72 單位／秒，遇牆、平台邊緣或身體會轉向。雞尾酒接觸後先跟隨角色，接地後才計入。 [房間流程](../Assets/Scripts/Runtime/Stages/Day3/Day3Route.cs) · [巡邏程式](../Assets/Scripts/Runtime/Stages/Day3/Day3Patrol.cs) · [收集程式](../Assets/Scripts/Runtime/Stages/Day3/Day3Collectible.cs)

### 20 間房的角色配置

每間房都是 20 × 11.25。表中的 `Spawn` 是房間內的本地座標，也是重生檢查點。相鄰房間可從邊緣接續，出口會先檢查目的位置能否容納角色，需要時改用該房 `Spawn`。

| 房間 | 名稱 | Spawn `(x, y)` | 酒瓶 | 巡邏者 | 雞尾酒 |
| --- | --- | --- | ---: | ---: | ---: |
| 3-1 | 留位置 | (0.9375, 5.77) | 2 | 0 | 0 |
| 3-2 | 台車 | (0.9375, 5.77) | 2 | 0 | 0 |
| 3-3 | 續攤 | (17.1875, 2.02) | 3 | 0 | 0 |
| 3-4 | 斷橋 | (0.9375, 8.27) | 3 | 1 | 0 |
| 3-5 | 下班 | (1.5625, 7.02) | 2 | 0 | 0 |
| 3-6 | 轉角 | (0.9375, 5.77) | 2 | 1 | 1 |
| 3-7 | 電梯井 | (0.9375, 6.395) | 3 | 0 | 1 |
| 3-8 | 感應門 | (17.8125, 2.02) | 1 | 1 | 1 |
| 3-9 | 下坡 | (0.9375, 8.895) | 1 | 0 | 1 |
| 3-10 | 回家 | (1.5625, 8.895) | 2 | 1 | 1 |
| 3-11 | 酒灘 | (0.9375, 7.645) | 3 | 0 | 1 |
| 3-12 | 鐵捲門 | (0.9375, 5.77) | 1 | 0 | 1 |
| 3-13 | 滑道 | (0.9375, 7.645) | 1 | 0 | 1 |
| 3-14 | 保全 | (0.9375, 2.02) | 2 | 1 | 1 |
| 3-15 | 最後一哩 | (18.4375, 2.02) | 3 | 0 | 1 |
| 3-16 | 環線 | (0.9375, 9.52) | 2 | 0 | 1 |
| 3-17 | 轉椅 | (0.9375, 9.52) | 2 | 1 | 1 |
| 3-18 | 兩扇門 | (2.1875, 9.52) | 2 | 1 | 1 |
| 3-19 | 時差 | (0.9375, 5.145) | 2 | 0 | 1 |
| 3-20 | 回家 | (15.3125, 6.395) | 2 | 1 | 1 |
| **合計** | | | **41** | **8** | **15** |

房間表依 `Day3Route.rooms` 的場景參照順序排列。靜態查核另發現，Day3 的全關跌落門檻為世界座標 y = −2，而 3-20 的房間原點 y = −11.25，重生點換算後約為 y = −4.855。這個落差的實際遊玩影響尚待確認。 [Day3 場景](../Assets/Scenes/Day3.unity) · [房間 Prefab](../Assets/Prefabs/Day3/ReferenceRooms) · [跌落判定](../Assets/Scripts/Runtime/Levels/LevelProgressController.cs)

## 練習與測試場景

| 場景 | 角色／出生點 | 行為 |
| --- | --- | --- |
| [JumpPractice](../Assets/Scenes/JumpPractice.unity) | Runner／(−8.5, −2.81) | `RunnerLoadout`，共用跑跳，預設單跳，醉度 0–3，E／K。低於 y = −6.2 或按 R 回出生點 |
| [SkillSandbox](../Assets/Scenes/SkillSandbox.unity) | Runner／(−8, 1.1) | `WebPuzzleLoadout`，共用跑跳，預設單跳，可用畫面按鈕加上二段跳。醉度 0–3，E／K，J 可試一階放屁、二階衝→丟、三階升天→衝→丟。低於 y = −5 或按「重來」回出生點 |
| [DialogueDemo](../Assets/Scenes/DialogueDemo.unity) | Runner／(−5, −2.15) | `RunnerLoadout`，共用跑跳，預設單跳。開場自動播對話，靠近右側路燈可按 F 調查 |
| [IntroDemo](../Assets/Scenes/IntroDemo.unity) | Canvas 走廊角色／(−800, −200) | 走速 350、起跳 650、重力 1800，單位為 Canvas 座標。左右界 −820 至 820，地面 y = −200，跑步動畫 12 fps |

暫停選單的 `Unlimited Jumps` 預設關閉。它是可切換的執行期設定，表中的單跳指各場景預設配置。 [開場 Prefab](../Assets/Prefabs/OMDB_InteractiveIntro.prefab) · [試驗場 Loadout](../Assets/Settings/CharacterAbilities/WebPuzzleLoadout.asset) · [遊戲選單](../Assets/Scripts/Runtime/Presentation/UI/SimpleGameMenu.cs)
