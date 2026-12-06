# 各關角色數值與設定

依目前工作區已儲存的 Unity 6000.5.5f1 場景、Prefab、Loadout 與執行程式核對。2026-12-01 複查 3-18 新版地形、動畫、回程存點與 Day4 自動路線。2026-11-30 複查 3-11～3-20 的定位圖、工廠物件、出生點、酒瓶顯示及雞尾酒數量，並更新 Day2 電線與補酒位置。2026-11-29 驗證 D2 的單瓶路線從開場教學通過七個檢查點並進入 D3 的 3-0。2026-11-28 複查 D2 原圖對位後的酒瓶、推車和終點，並在 `Beer 05` 移到 2-3 入口後實測到橋樑房間。2026-11-26 複查 D2 的一瓶持酒上限和放屁教學的扣酒時機，以及 D3 的隱藏存點、R 重生、酒醒後身體的保留與回收、3-0 和 3-7 的出生點對位、3-12～3-20 的出口與機關調整，同日核對共用 HUD 的一、二、三罐呈現與場景接線。座標與距離以 Unity 單位表示。開場走廊使用 Canvas 座標。正式流程為 Opening → Day1 → Day2 → Day3 → Day4 → Day5 → 標題。跳躍練習與測試場列於文末。

2026-12-04 核對 `RunnerLoadout` 改用 `RunnerDrunkGrade`，Day1 和跳躍練習的醉度上限為 1。`SkillSandbox` 的 `WebPuzzleLoadout` 使用 `DrunkGrade`，上限 3。 [醉度資產](../Assets/Settings/CharacterAbilities/RunnerDrunkGrade.asset)

2026-12-04 核對 Day1 至 Day5 的完成事件與選關入口。從標題開始故事時，在 Day4 的 3-20 出口結算，玩家可回標題或前往 Day5。從選關地圖進入時，前三天出口也直接接下一天，單關成績可至排行榜登記。 [排行榜](Leaderboard.md)

2026-12-04 核對 Day3、Day4 共用的 `BottleLoop` 及七瓶酒的新位置。兩關最多持有 1 瓶酒。關閉 `Unlimited Jumps`，由 P 從 3-0 連續通過 3-20 並抵達 Day5，零重試。 [酒瓶規則](../Assets/Settings/Day3/BottleLoop.asset) · [房間配置](../Assets/Settings/Day3/Day3Reference.json)

2026-12-04 更新 Day2～Day5 的酒瓶回補。K 放屁用掉哪一瓶，那一瓶在 2.5 秒後、吉姆離開瓶位時補回。Day3～Day5 收回身體或換房清除身體時，該身體用掉的酒瓶立即補回。 [第二天酒瓶](../Assets/Scripts/Runtime/World/Pickups/Day3Bottle.cs) · [酒瓶錨點](../Assets/Scripts/Runtime/Stages/Day3/Day3AnchorBottle.cs) · [身體控制器](../Assets/Scripts/Runtime/Stages/Day3/Day3BodyController.cs)

2026-12-04 展場調整：站立與跳躍沿用原碰撞框。接觸傷害採置中的獨立受傷框，寬度 90%、高度 80%。第一、二天的線性存點感應延伸至房間高度，經過上層也能記錄。

2026-12-05 一階身體踏板保留頂面 0.08 單位容錯。吉姆從下方跳起時，若最高點碰進踏板且上方有空間，會自動站上去。在 3-11 從下方落腳後，連續 500 個物理更新站立高度穩定，並可再次起跳。從 3-0 起，清醒且有身體可收回時，目標正上方會顯示目前裝置的按鍵與「回收」，靠近時整框淡到 25% 不透明度。

簡單模式預設關閉。可按鍵盤 F7 開關。2026-12-06 更新關閉時機，每天通關、跳到別天或回標題時關閉。 [展場設定](企劃/README.md#展場每人二十分鐘)

2026-12-05 核對補給範圍。第二天 2-1～2-8、第三天 3-0～3-10、第四天 3-11～3-20、第五天 4-1～4-20 各房入口附近多一瓶普通酒。2-1 和 3-0 在首瓶教學完成後才補給。補給酒也能作為身體錨點（第三到第五天），並沿用放屁後 2.5 秒且離開瓶位的回補條件。第一天和純劇情房沿用原酒瓶配置。 [簡單模式程式](../Assets/Scripts/Runtime/Debug/EasyModeSupplies.cs)

開啟簡單模式時，第二至第四天可持有 2 瓶，第五天可持有 3 瓶，左上角會顯示對應的酒罐數。關閉時保留已喝到的酒。第五天花 2 瓶留下二階身體時，原本持有的第 3 瓶會保留。暫時消失的地板保留淡色上緣，碰撞仍依各天的世界切換規則。

2026-12-05 在 Unity Play Mode 逐房核對 49 個補給點。第二天實測碰酒、放屁和回補。第三天實測用補給酒留下身體，再關閉簡單模式並收回。

2026-12-05 補給點避開吉姆目前站的位置和房間重生點，下方 1.6 單位內也不放，避免進房或重生時自動喝掉。原本 3-4 的補給放在重生點上，進房即喝；修正後改放在平台邊緣外側的空中。3-16 的起點平台左邊是房間邊界，右邊 1.25 單位已有原酒瓶，再過去是落差和玻璃門，因此不放補給。修正後在 Play Mode 逐房進入並先放屁清空：第二天 7 個存點房、第三天 10 房、第四天 9 房、第五天 20 房都有補給，進房後皆未被自動拾取。實測第三天持有 2 瓶時第三瓶不會被撿走，關閉簡單模式後保留第 2 瓶、放屁後上限回到 1 瓶。第五天持 3 瓶留下二階身體，扣 2 瓶並保留 1 瓶。未啟用地板的淡色上緣改為 0.045 單位寬、55% 不透明度，在第二、三、四天確認可見。

第二至第五天的酒罐在持有時顯示空罐輪廓，消耗後按實際補酒進度顯示金色液面，恢復拾取時亮回藍罐。

Unity Play Mode 已逐瓶確認第二天的 18 瓶都能在放屁後補回。重新走回教學第一瓶能再喝一次，教學只觸發一次。倉庫 3-1、工廠 3-11 和捷運 4-1 已測試留身體後換房再回來，捷運二階身體用掉的兩瓶也都補回。

2026-12-01 在 Unity Play Mode 核對 Runner 播完死亡動畫才重生，以及 Day3、Day4 前後換房時的陷阱緩衝。

2026-12-02 核對合併後的 Runner Prefab、受傷流程與輸入資產。原本的跑跳數值和換房緩衝沿用。受傷 0.3 秒後可主動按跳躍或技能鍵提早重生，未操作時由 Animator 播完死亡動畫再重生。同日同步 Day5 捷運站場景。

2026-12-03 核對共用 Runner 的快速重生、死因動畫，以及倉庫與工廠的死因分類。倉庫污水使用溺水動畫，工廠廢棄物與齒輪使用撲倒。 [受傷與動畫](CharacterHazards.md)

## 各關主角速查

| 正式場景 | 主角與 Loadout | 跑速／地面起跳速度／重力倍率 | 角色初始位置 `(x, y)` | 主要設定 |
| --- | --- | --- | --- | --- |
| [Opening](../Assets/Scenes/Opening.unity) | `IntroStage` 的 Canvas 角色 | — | — | 開場與標題演出，開始後直接進入 Day1 |
| [Day1 夜間辦公室](../Assets/Scenes/Day1.unity) | Runner／`RunnerLoadout` | 5.78125／10.3125／3.185525 | (2.0618749, 1.585) | 清醒開始，醉度 0–1，單跳，E 增醉、K 放屁 |
| [Day2 夜歸街道](../Assets/Scenes/Day2.unity) | Runner／`Day2Loadout` | 5.78125／10.3125／3.185525 | (0.92, 2.45) | 清醒開始，最多 1 瓶，單跳，碰酒或 E 補酒、K 放屁 |
| [Day3 倉庫](../Assets/Scenes/Day3.unity) | Runner／`Day3Loadout` | 5.78125／10.3125／3.185525 | (−12.1875, 1.4575) | 3-0～3-10，0–1 瓶，單跳，J 留身體／收回、K 放屁 |
| [Day4 工廠](../Assets/Scenes/Day4.unity) | Runner／`Day3Loadout` | 5.78125／10.3125／3.185525 | (120.9375, 8.27) | 3-11～3-20，0–1 瓶，單跳，J 留身體／收回、K 放屁 |
| [Day5 捷運站](../Assets/Scenes/Day5.unity) | Runner／`Day5Loadout` | 5.78125／10.3125／3.185525 | (0.9375, 3.895) | 4-1～4-20，0–2 瓶，單跳，J／K、二階身體拋射，世界逐筆延遲 3 秒。第三軌會觸發受傷。 [Loadout](../Assets/Settings/Day5/Day5Loadout.asset) · [酒瓶規則](../Assets/Settings/Day5/Day5BottleLoop.asset) |

五關的 Runner 場景實例共用下列跑跳與物理設定。Day2 將主角的繪製順序覆寫為 50，Day1、Day3、Day4 沿用 Prefab 的 15。表中的「角色初始位置」是場景儲存的 Runner 位置，關卡控制器的 `start` 是本輪的初始存檔點。 [Runner Prefab](../Assets/Prefabs/Runner.prefab) · [關卡進度程式](../Assets/Scripts/Runtime/Levels/LevelProgressController.cs)

左上角的 `DrunkMeter` 以角色目前 Loadout 套用後的 `MaximumGrade` 選擇圖組，並在 `GradeChanged` 時立即更新。Day2～Day4 顯示一罐。2026-12-01 核對 Day1～Day4 的醉意畫面接線。角色醉度高於 0 時立即出現彩色醉意邊框，並用 12% 不透明度的黑色遮罩讓場景略微變暗。清醒時兩者隱藏。Day1 只顯示醉意畫面效果，其他正式關卡另顯示醉意圖示和依世界切換狀態變色的細框。 [HUD 與世界狀態](WorldStates.md)

## 共用 Runner 數值

| 項目 | 目前設定 |
| --- | --- |
| 基礎跑速／地面加速度／空中加速度 | 5.78125 單位／秒；50／29.6875 單位／秒² |
| 滑面加速度／反向煞車減速度 | 6.5625／12.5 單位／秒² |
| 無輸入空中減速比例／空中超速減速度 | 0.35；7.8125 單位／秒²，放開方向滑出滑面邊緣時保留速度，直到重新落地或在空中輸入方向 |
| 地面起跳／作弊空中跳速度 | 10.3125／11.5 單位／秒 |
| 離地後仍可起跳／跳躍輸入緩衝 | 0.15／0.12 秒 |
| 跳躍重力 | 按住跳躍且垂直速率小於 1.71875 時減去 0.5 倍基礎重力；起跳上升途中放開時加上 1.4 倍；下落時額外加上 0.5 倍 |
| 基礎重力／下落速度上限 | Rigidbody2D 重力倍率 3.185525，乘專案重力 −9.81，約 −31.25 單位／秒²；Motor 在物理步進前以 14.84375 單位／秒限制下落 |
| Rigidbody2D／碰撞盒 | Dynamic，質量 1，鎖定 Z 旋轉，連續碰撞。BoxCollider2D 為 0.6075 × 1.045，偏移 (0, −0.1775)，圓角 0.04，物理材質摩擦與彈性皆為 0 |
| K 放屁 | 成功消耗 1 階醉度或 1 瓶、且移動權空閒時，垂直速度至少提高到 8.75 單位／秒，保留既有水平速度與較高的上升速度。空中可再次使用，耗盡後停止觸發。放屁動畫約 0.69 秒 |
| 受傷／重生 | 依死因播放觸電、踩玻璃、溺水、下墜或撲倒。角色停 0.2 秒後回檢查點，死因動畫由原處的 `DeathCorpse` 替身播完後淡出。重生時清除醉度、進行中的技能與世界切換 |
| 主角畫面 | `Visual` 縮放 0.35，垂直偏移 0.067。以移動、接地、跳落、喝酒、放屁及受傷狀態切換動畫。2026-12-02 核對移動平台，放開方向鍵時維持站立，主動走動時以角色相對平台的速度判定動畫與朝向 |

2026-11-30 核對共用輸入資產與暫停選單的鍵盤自訂操作。本文件提到的鍵名皆為預設值。玩家可在暫停選單的 `Controls` 點選按鍵圖示，分別修改各動作的主鍵與備用鍵。設定保存後會套用至各關，並可用 `Restore Defaults` 恢復。

2026-12-02 核對跑跳、接瓶、重試和手把操作。空中沒酒時最多可提前 0.08 秒按放屁；實際撿到才消耗一瓶並推進。第二、三天首次教學保留用酒。受傷可略過時，畫面會標示目前的跳躍鍵。左搖桿或十字鍵左右移動，下方鍵（Xbox A）跳躍。K 放屁對應左方鍵（Xbox X），備用鍵為右扳機。十字鍵四向也用於第五天拋射瞄準。J 留下／收回身體對應右肩鍵（Xbox RB）。Select 回存檔點，Start 暫停。鍵盤預設以 A／D 或左右方向鍵移動，Space、W 或 ↑ 跳躍。R 回到目前存檔點，X 重開關卡。除錯飛行以 G 切換，速度為 20 單位／秒，按住 Shift 加速至 36 單位／秒。飛行碰到存檔點會登記，按 R 會退出飛行並在該點恢復正常移動。 [輸入資產](../Assets/Settings/InputSystem_Actions.inputactions) · [移動程式](../Assets/Scripts/Runtime/Characters/PlatformerMotor.cs) · [技能控制器](../Assets/Scripts/Runtime/Characters/Abilities/CharacterAbilityController.cs) · [受傷與動畫](CharacterHazards.md)

2026-12-05 更新測試操作。鍵盤 E 加酒，M 開選關地圖，H 播過關幻影，Ctrl＋←／→ 切房，F1～F5 跳關。鍵鼠可操作暫停選單的 `Unlimited Jumps`。手把的放屁、留身體、對話、暫停與回存檔點沿用原有按鍵。 [輸入資產](../Assets/Settings/InputSystem_Actions.inputactions)

遊玩時按 **X**（`ResetLevel`）立即重開目前關卡。Day1～Day4 與跳躍練習會重新載入同一場景，恢復該關起點與本輪進度。技能試驗場沿用暫停選單的原地重開流程。 [遊戲選單](../Assets/Scripts/Runtime/Presentation/UI/SimpleGameMenu.cs)

2026-11-30 核對 Day1 與 Day2 的自動通關路線。預設按 **O** 啟動。啟用後從目前的存檔點走路線，途經下一個存檔點時接續移動。自動操作使用正常跑跳與 K，會逐頁確認對話及圖卡，並在 Day2 首瓶教學顯示按鍵提示後確認 K。再按 O 可接手。 [Day1 路線](../Assets/Resources/Autopilot/Day1.txt) · [Day2 路線](../Assets/Resources/Autopilot/Day2.txt)

### 二段跳與空中放屁

- Day1～Day4 預設只提供一次地面起跳。正常玩法以 K 放屁作為第二段上升，每次花 1 瓶酒或 1 階醉度。空中成功撿到下一瓶可以立即再按 K，讓同一次起跳接到第三段或更多段上升。 [移動程式](../Assets/Scripts/Runtime/Characters/PlatformerMotor.cs) · [技能控制器](../Assets/Scripts/Runtime/Characters/Abilities/CharacterAbilityController.cs) · [Day2 酒瓶拾取](../Assets/Scripts/Runtime/World/Pickups/Day3Bottle.cs) · [Day3 酒瓶拾取](../Assets/Scripts/Runtime/Stages/Day3/Day3AnchorBottle.cs)
- 暫停選單的 `Unlimited Jumps` 是普通空中跳的作弊入口，預設關閉，以鍵盤或滑鼠操作。開啟時，每次在空中按跳躍以 11.5 單位／秒起跳。 [遊戲選單](../Assets/Scripts/Runtime/Presentation/UI/SimpleGameMenu.cs)

## Day1 · 夜間辦公室

- 2026-12-04 核對 HUD。場景停用 `Drunk Meter`，隱藏左上角的醉意圖示與底框。 [Day1 場景](../Assets/Scenes/Day1.unity)
- 2026-11-28 核對進場演出。鏡頭與 Day2 首瓶教學共用平滑聚焦，0.65 秒內將正交尺寸縮至原本的 56%，跟隨角色走到碎玻璃前。最後一句確認後以 0.65 秒拉回鏡頭，再恢復操作。 [Day1 場景](../Assets/Scenes/Day1.unity) · [敘事接線](Narrative.md)
- `RunnerLoadout` 裝有 `RunnerDrunkGrade` 與 `DelayedWorld`。本關 0 瓶實體酒，E 可手動增加醉度，上限 1。每次醉度變更立即生效，世界在最後一次變更後 0.8 秒跟進。 [RunnerLoadout](../Assets/Settings/CharacterAbilities/RunnerLoadout.asset) · [醉度資產](../Assets/Settings/CharacterAbilities/RunnerDrunkGrade.asset)
- 2026-12-06 核對密道入口。牆面遮住入口、第一盞壁燈和走進去的吉姆。到燈下時揭開密道並觸發第一段密道對話。離開上路或重生後，密道重新隱藏。 [Day1 地圖](Day1.md)
- 初始檢查點是 `Start` (0.28062487, 1.390625)。往後三個檢查點依序為 Office (21.328125, 1.390625)、Service (41.28125, 5.765625)、Stairwell (63, 1.390625)。低於世界座標 y = −1 觸發跌落。危險包括碎玻璃、墜落燈管及轉椅，電梯出口進入 Day2。 [Day1 場景](../Assets/Scenes/Day1.unity) · [Night Office Prefab](../Assets/Prefabs/Day1/Assemblies/Night%20Office.prefab)
- 密道的打牌 NPC 於密道揭開後顯示。接近範圍為 4 × 1.8，中心在本地 (0, 0.75)。打牌循環每格 0.18 秒，逃跑每格 0.08 秒，播完隱藏。靠近同事會觸發逃跑和後續對話。 [打牌 NPC Prefab](../Assets/Prefabs/NPCs/Tunnel%20Card%20Players.prefab) · [敘事接線](Narrative.md)

## Day2 · 夜歸街道

- `Day2Loadout` 使用獨立的 `Day2DrunkGrade`，最多持有 1 瓶。滿額時保留原地的酒，按 K 花掉後可立即拾取下一瓶。最後一次醉度變更後 0.8 秒更新世界，階段 0 使用清醒路面，階段 1 使用酒醉路面與橋。死亡或按 R 重生會還原 18 瓶酒。初始檢查點是 `Start` (1.25, 2.02)。低於世界座標 y = −3 觸發跌落。2026-11-28 以預設單跳與既有酒瓶核對西側高櫃、窄櫃及終點櫃。 [Day2Loadout](../Assets/Settings/Day2/Day2Loadout.asset) · [醉度資產](../Assets/Settings/Day2/Day2DrunkGrade.asset) · [Day2 場景](../Assets/Scenes/Day2.unity)
- 第一次碰 `Beer 01` 會進入放屁教學。鏡頭聚焦 0.65 秒、角色變化 1.1 秒、用力演出 1.8 秒，前兩段台詞用思考泡泡框，之後等待新按一次放屁鍵：鍵盤預設為 K，用手把時提示改成 Xbox X。蓄力時以角色變形和色彩呈現。按下後扣掉 1 瓶，播放放屁動畫並顯示「消耗 1 瓶酒」。教學暫時調整重力和水平移動，引導角色落到 `Training Left`，落腳餘量 0.9 單位，鏡頭拉回 0.65 秒。2026-12-02 核對結尾圖卡，顯示目前綁定的按鍵，確認後恢復操作。 [Day2 場景](../Assets/Scenes/Day2.unity) · [教學程式](../Assets/Scripts/Runtime/Presentation/Animation/FirstDrinkTutorial.cs)
- 2026-12-03 核對首瓶酒教學的結尾圖卡，插圖循環播放吉姆的放屁動畫。 [劇情接線](Narrative.md)
- 第 5 段醉漢的接觸區為 0.7 × 1.72，會跟隨醉步移動。以放置位置為基準，範圍約為左 1.1 至右 1.05 單位，20 秒一輪。第 8 段阿彌陀佛姐在原點向右 3.75 單位內騎車折返，場景接觸區為 0.8 × 1.7；泡泡顯示 2 秒、停 3 秒，出現與消失各淡化 0.15 秒。兩位 NPC 都以觸發區讓角色重生，並顯示短台詞。 [Day2 關卡指南](Day2.md) · [Day2 場景](../Assets/Scenes/Day2.unity)

| 區段 | 啤酒 | 檢查點 `(x, y)` | 角色相關配置 |
| --- | ---: | --- | --- |
| 1 | 2 | (1.25, 2.02) 起始重生點 | 第一瓶教學、左側高台 |
| 2 | 2 | (20.5, 2.02) | 西側推車往返 x = 22～30.25，`Beer 04` 在高櫃前空中 (30.5, 4.75)，可接第二次 K |
| 3 | 3 | (40.5, 2.02) | `Beer 05` 在入口路面 (40.25, 1.25)。按 K 登窄電箱，在箱頂 (46.875, 3.125) 撿 `Beer 06`，等待路面升起後通過長電線區，再登橋前高台 |
| 4 | 1 | (60.5, 2.02) | 移位的醉態橋、推車 |
| 5 | 2 | (80.5, 2.02) | 醉漢、降低的醉態路面 |
| 6 | 2 | (100.5, 2.02) | 短電線、街尾高台 |
| 7 | 2 | (120.5, 2.02) | 推車、兩條高處短電線 |
| 8 | 4 | (140.5, 2.02) | 跳過推車路線上方的小電線，由棚架右側細柱起跳，空中撿 `Beer 12` (155.625, 4.625) 接第二次 K 登櫃，出口通往 Day3 |

酒瓶數與檢查點取自場景使用的八個巢狀房間 Prefab。 [Night Street 組合](../Assets/Prefabs/Day2/Assemblies/Night%20Street.prefab) · [Day2 房間 Prefab](../Assets/Prefabs/Day2/Rooms)

## Day3／Day4 · 倉庫與工廠

- 每個房間進入時從 0 瓶開始，碰到酒瓶即拾取並記住返回位置，最多 1 瓶。K 放屁和 J 留身體都花掉這瓶。持酒時碰到其他酒瓶，酒瓶留在原地。角色有酒即對應微醺世界，0 瓶對應清醒。每次酒量變更各自排入 0.8 秒的世界切換佇列。 [Day3Loadout](../Assets/Settings/Day3/Day3Loadout.asset) · [BottleLoop 資產](../Assets/Settings/Day3/BottleLoop.asset) · [佇列實作](../Assets/Scripts/Runtime/Stages/Day3/Day3LoopMechanicDefinition.cs)
- 有酒和對應錨點時按 J，在角色腳底上方 0.17 單位放置身體，再回到錨點上方 0.82 單位。身體的單向碰撞盒為 1.3125 × 0.34375，可站上、壓感應區、擋光束及擋巡邏者。酒醒、世界切回清醒時，身體仍留在原地。清醒時按 J 可收回最後一具身體並返回酒瓶，該身體消耗的酒瓶立即補回，離開酒瓶的位置後可再撿。待處理的世界切換繼續排程。 [身體控制器](../Assets/Scripts/Runtime/Stages/Day3/Day3BodyController.cs) · [酒瓶錨點](../Assets/Scripts/Runtime/Stages/Day3/Day3AnchorBottle.cs) · [身體 Prefab](../Assets/Prefabs/Day3/Body%20Platform.prefab)
- 2026-12-03 在 Unity 核對工廠 3-14 的貼牆放置。倉庫與工廠放置時會檢查身體碰撞及圖像的寬度，最近的可用位置最多左右挪一格（0.625 單位）。3-14 的身體移開牆面後仍能壓住感應區。附近放不下時保留酒瓶與角色位置。捷運站允許在狹窄處留身體，供二階連續拋射使用。關閉 `Unlimited Jumps` 後，P 路線通過工廠全部 10 房，零重試。 [身體控制器](../Assets/Scripts/Runtime/Stages/Day3/Day3BodyController.cs)
- 換房清除持酒、身體與世界排程。死亡或按 R 回當前房間的存檔點並恢復酒瓶。X 在 Day3 回 3-0，在 Day4 回 3-11。巡邏者跑速為 1.72 單位／秒，遇牆、平台邊緣或身體會轉向。 [房間流程](../Assets/Scripts/Runtime/Stages/Day3/Day3Route.cs) · [巡邏程式](../Assets/Scripts/Runtime/Stages/Day3/Day3Patrol.cs)
- 2026-12-05 核對 3-0 教學演出。酒瓶的房間座標為 (9.6875, 0.625)。首次撿取後，吉姆走到酒瓶左側 x = 8.1375 喘氣，醒來後可直接往右走。提示出現後，玩家按 J 或手把右肩鍵才會留身體。醉倒前會確認放置空間。閃黑時耗掉這瓶酒並回到酒瓶位置。留下的殘像圖像貼齊步道，可踩的碰撞高度維持原有設定。圖卡播放倒下動畫並顯示留殘像的按鍵。 [3-0 房間 Prefab](../Assets/Prefabs/Day3/ReferenceRooms/Room%20L3-0.prefab) · [劇情接線](Narrative.md)
- 2026-12-05 核對 3-0 倉庫入口。一般模式只有一瓶教學酒。玩家按一次技能鍵留下身體後即可沿平路向右前進。3-1 可以自由放置身體，工作人員開啟提示也只顯示文字。 [3-0 房間 Prefab](../Assets/Prefabs/Day3/ReferenceRooms/Room%20L3-0.prefab)
- 2026-11-30 在 Unity 核對 Day3 的 3-4、3-6、3-10 共用警衛 Prefab。8 格步行動畫每 0.96 秒循環，手電筒隨巡邏方向翻轉。Day4 的 3-14、3-17、3-18、3-20 分別使用直立機器人、轉椅、輪式機器人和機械手臂的 8 格動畫。四房的巡邏起點依序為房間座標 (7.1875, 1.25)、(12.1875, 5)、(7.8125, 1.25)、(9.6875, 1.25)。 [警衛 Prefab](../Assets/Prefabs/Day3/Guard.prefab) · [步行動畫](../Assets/Animation/NPCs/GuardWalk.anim) · [工廠美術接線](../Assets/Scripts/Editor/Stages/Day4RoomArt.cs)
- 2026-11-30 在 Unity 核對 Day4 的嘔吐 OL。她位於 3-11 右下平台，房間座標為 (15.3125, 1.25)。Runner 進入 5.5 × 3.125 的演出觸發區時，播放 2.62 秒的嘔吐與向右跑離動畫，離場後於場景重載時重新出現。演出觸發區可穿過。 [嘔吐 OL Prefab](../Assets/Prefabs/NPCs/Vomit%20Office%20Worker.prefab) · [3-11 房間 Prefab](../Assets/Prefabs/Day3/ReferenceRooms/Room%20L3-11.prefab)
- 2026-11-30 核對 Day4 嘔吐物的雙向滑行、滑出邊緣與重生。踩上嘔吐物後，放開方向會維持水平速度。按反方向時先以 12.5 單位／秒² 減速，再以 6.5625 單位／秒² 向反方向加速。滑出邊緣會帶著速度落下，踩回乾地時恢復抓地。橘色嘔吐物的圖像跟隨各自的可踩碰撞，清醒／微醺切換時一併更換。觸發受傷的區域顯示工廠廢棄物。3-11 的底板與廢棄物跟隨原圖切換，3-16 的滑道右端在房間座標 x = 11.25。 [移動程式](../Assets/Scripts/Runtime/Characters/PlatformerMotor.cs) · [工廠美術接線](../Assets/Scripts/Editor/Stages/Day4RoomArt.cs)

### 兩關的 21 間房

2026-12-04 核對工廠 3-19 的醉態踏板。低踏板和上層長平台在世界切回清醒後多保留 0.2 秒。 [3-19 房間 Prefab](../Assets/Prefabs/Day3/ReferenceRooms/Room%20L3-19.prefab) · [房間配置 JSON](../Assets/Settings/Day3/Day3Reference.json)

倉庫 11 間房共有 0 個調酒、22 瓶啤酒。2026-12-05 移除 3-0 的兩瓶練習酒。2026-12-03 移除 3-7 與 3-8 的調酒，並同步更新重建資料。 [Day3 場景](../Assets/Scenes/Day3.unity) · [房間配置 JSON](../Assets/Settings/Day3/Day3Reference.json)

2026-12-03 核對倉庫與工廠的障礙物描邊設定。靜態致死機關保留紅色描邊。3-11、3-12、3-17 共用美術的廢棄物隨各自的圖片顯示描邊。 [危險物描邊規則](企劃/關卡世界.md#六畫面上的字)

2026-12-02 在 Unity Play Mode 核對倉庫與工廠的 10 個感應按鈕。3-8、3-10 的待機燈效每 3 秒循環一次，工廠每 2 秒循環一次。感應生效時常亮，解除或重生後恢復慢閃。 [感應機關規則](企劃/關卡世界.md#五機關清單)

2026-12-03 在 Unity 核對 3-12（D4-2）的新版前景與出口。右側出口碰撞頂面在房間本地 y = 6.25，與圖面 y = 320 像素對齊。出口前走道頂面在 y = 5，清醒時一次地面跳跨上 1.25 單位高的出口。關閉 `Unlimited Jumps` 後，P 自動路線約 7.6 秒從 3-12 進入 3-13，零重試。 [房間配置 JSON](../Assets/Settings/Day3/Day3Reference.json) · [新版前景](../Assets/Import/D4/前景/3-12.png)

2026-12-04 在 Unity 從 3-20 搭升降梯通過左上出口，核對工廠與捷運站亮燈、地圖跑步和 Day5 載入。現在玩家可在結算選擇繼續玩第五天，或從標題選「第五天／捷運站」進入 4-1。兩條路線使用同一個初始存檔點 (0.9375, 3.895)。 [關卡流程](Day3.md)

2026-12-01 在 Unity 核對 3-17 下層踏板旁的 200 像素垃圾圖。世界切回清醒後，右踏板仍保留 2 秒。也確認 3-20 的感應開關會升起通往升降梯的三塊踏板，並以 P 路線通過工廠十間房。 [工廠美術對位](Day3.md) · [3-17 房間 Prefab](../Assets/Prefabs/Day3/ReferenceRooms/Room%20L3-17.prefab)

2026-12-01 在 Unity 核對 3-6 木箱下方的垃圾、3-7 清醒與微醺共用的逐格廢水，以及 3-9 兩側垃圾與彈跳沙發。3-9 的沙發和碰撞往右移 0.625 單位，沙發碰撞左緣位於房間 x = 10，實測 Runner 落上去能彈起。 [倉庫美術對位](Day3.md) · [倉庫美術接線](../Assets/Scripts/Editor/Stages/Day3RoomArt.cs)

2026-12-01 核對 3-18 修訂後的下層。輸送帶踏面 y = 3.75，廢棄物底部 y = 3.125，右側門洞位於 y = 4.375～5.625。警示牌遇到感應橋或坑底即停止落下，兩道感應門退到最後一格才開放通行。輪式機器人以圖像寬度提前在坑壁前轉向。從 3-19 走回來會抵達 3-18 的預設存檔點 (2.1875, 9.52)，按 R 可重置警示牌與感應機關。關閉 `Unlimited Jumps` 後，P 自動路線通過 Day4 全部十房，零重試。 [房間配置 JSON](../Assets/Settings/Day3/Day3Reference.json) · [3-18 房間 Prefab](../Assets/Prefabs/Day3/ReferenceRooms/Room%20L3-18.prefab)

2026-11-30 核對 3-17 下層踏板的清醒切換。花掉最後一瓶酒後，左側踏板隨世界切回清醒升起，右側踏板再保留 2 秒才切成廢棄物。兩塊踏板同時升起時按 R，會立即恢復清醒配置並取消待處理的切換。關閉 `Unlimited Jumps` 後，P 路線越過下層踏板並搭台車進入 3-18，零死亡。 [房間配置 JSON](../Assets/Settings/Day3/Day3Reference.json) · [3-17 房間 Prefab](../Assets/Prefabs/Day3/ReferenceRooms/Room%20L3-17.prefab)

2026-11-29 核對兩關的房間清單、攝影機範圍、Spawn、檢查點、技能配置與場景切換。3-10 的右出口完成 Day3，地圖動畫從倉庫跑到工廠，並載入 Day4 的 3-11。3-20 的上出口完成 Day4。

2026-11-29 套用新版倉庫與工廠素材後，在 Unity 複查兩關的 Runner、`Day3Loadout`、出生點和 21 個房間存檔點。工廠重建時將 3-17 下層已開通的通道同步到 [房間配置 JSON](../Assets/Settings/Day3/Day3Reference.json)。

每間房都是 20 × 11.25。表中的 `Spawn` 是房間內的本地座標，也是進房時自動登記的隱藏存檔點。觸碰同房的額外存檔點可更新重生位置。正向換房會先檢查目的位置能否容納角色，需要時改用該房 `Spawn`。回上一房時接續上一房的出口側，原高度受阻時會搜尋該出口同層可站立的固定踏面。2026-11-29 核對現有 12 條回程連線與返回後的重生位置。 [Day3 存檔點](Day3.md)

2026-12-05 實測 3-9 折返 3-8。玩家回到右側出口，感應門維持開啟。立即轉身也可通過，來回零死亡。重試 3-8 後，感應門恢復原本的解謎狀態。 [3-8 房間配置](../Assets/Settings/Day3/Day3Reference.json)

2026-12-05 實測 3-16 與 3-17 連續折返 6 次。每次都在進房後 0.5 秒內成功換房，零死亡。停下後留在當前房間，重生點也跟著房間更新。 [換房程式](../Assets/Scripts/Runtime/Stages/Day3/Day3Route.cs)

2026-12-05 在 Unity 核對飛行換房。Shift 加速飛過 3-16／3-17 的接縫並折返 6 次，再上下飛越 3-17／3-18，房號與預設存檔點都會跟著更新。按 R 回到新房存檔點，按 G 可在有空間時原地恢復操作。從飛行中的 3-9 啟動自動通關也會使用 3-9 的路線。 [換房程式](../Assets/Scripts/Runtime/Stages/Day3/Day3Route.cs)

Day3、Day4 往前或往回換房後有 0.5 秒可操作的陷阱緩衝。期間可以移動與跳躍，緩衝結束時若仍接觸陷阱就會受傷。跌落與出界照常判定。 [換房程式](../Assets/Scripts/Runtime/Stages/Day3/Day3Route.cs) · [關卡進度程式](../Assets/Scripts/Runtime/Levels/LevelProgressController.cs)

O 自動操作從當前房間的 `Spawn` 開始。飛行中按 O 會依角色所在的房間選擇路線，退出飛行後使用普通跑跳、J 和 K。 [Day3 操作](Day3.md)

2026-11-26 複查 3-14 → 3-15 的換房點。3-14 的角色從上層沙發彈到出口踏板，落地後再以一次地面跳進入 3-15，進房時登記 3-15 的預設重生點。 [3-14 出口](Day3.md)

| 房間 | 名稱 | Spawn `(x, y)` | 酒瓶 | 巡邏者 | 調酒 |
| --- | --- | --- | ---: | ---: | ---: |
| 3-0 | 倉庫外 | (7.8125, 1.4575) | 1 | 0 | 0 |
| 3-1 | 留位置 | (0.9375, 5.77) | 2 | 0 | 0 |
| 3-2 | 台車 | (0.9375, 5.77) | 2 | 0 | 0 |
| 3-3 | 續攤 | (17.1875, 2.02) | 3 | 0 | 0 |
| 3-4 | 斷橋 | (0.9375, 8.27) | 3 | 1 | 0 |
| 3-5 | 下班 | (1.5625, 7.02) | 2 | 0 | 0 |
| 3-6 | 轉角 | (0.9375, 5.77) | 2 | 1 | 0 |
| 3-7 | 電梯井 | (0.9375, 5.77) | 3 | 0 | 0 |
| 3-8 | 感應門 | (17.8125, 2.02) | 1 | 1 | 0 |
| 3-9 | 下坡 | (0.9375, 8.895) | 1 | 0 | 0 |
| 3-10 | 回家 | (1.5625, 8.895) | 2 | 1 | 0 |
| **Day3 小計** | | | **22** | **4** | **0** |
| 3-11 | 酒灘 | (0.9375, 8.27) | 3 | 0 | 0 |
| 3-12 | 鐵捲門 | (0.9375, 5.77) | 1 | 0 | 0 |
| 3-13 | 滑道 | (0.9375, 7.645) | 1 | 0 | 0 |
| 3-14 | 保全 | (0.9375, 2.02) | 2 | 1 | 0 |
| 3-15 | 最後一哩 | (18.4375, 2.02) | 3 | 0 | 0 |
| 3-16 | 環線 | (0.9375, 9.52) | 2 | 0 | 0 |
| 3-17 | 轉椅 | (0.9375, 9.52) | 2 | 1 | 0 |
| 3-18 | 兩扇門 | (2.1875, 9.52) | 2 | 1 | 0 |
| 3-19 | 時差 | (0.9375, 5.145) | 2 | 0 | 0 |
| 3-20 | 回家 | (15.3125, 6.395) | 2 | 1 | 0 |
| **Day4 小計** | | | **20** | **4** | **0** |
| **合計** | | | **42** | **8** | **0** |

房間表依兩個場景的 `Day3Route.rooms` 參照順序排列。3-0 的房間原點是 (−20, 0)，3-11 的房間原點是 (120, 0)。各房的跌落門檻是房間原點下方 2 單位。未經出口而落地在目前房間底部以下，或越過該房左右／上邊界 0.625 單位，也會以跌落方式回到已登記的存檔點。3-20 的房間原點 y = −11.25，世界座標跌落門檻為 y = −13.25，重生點為 y = −4.855。 [Day3 場景](../Assets/Scenes/Day3.unity) · [Day4 場景](../Assets/Scenes/Day4.unity) · [房間流程](../Assets/Scripts/Runtime/Stages/Day3/Day3Route.cs) · [房間 Prefab](../Assets/Prefabs/Day3/ReferenceRooms)

## 練習與測試場景

| 場景 | 角色／出生點 | 行為 |
| --- | --- | --- |
| [JumpPractice](../Assets/Scenes/JumpPractice.unity) | Runner／(−8.5, −2.81) | `RunnerLoadout`，預設單跳，醉度 0–1，E／K。低於 y = −6.2 或按 R 回出生點 |
| [SkillSandbox](../Assets/Scenes/SkillSandbox.unity) | Runner／(−8, 1.1) | `WebPuzzleLoadout`，預設單跳。醉度 0–3，E／K，J 可試一階放屁、二階衝→丟、三階升天→衝→丟。低於 y = −5 或按「重來」回出生點 |
| [DialogueDemo](../Assets/Scenes/DialogueDemo.unity) | Runner／(−5, −2.15) | `RunnerLoadout`，預設單跳。開場自動播對話，靠近右側路燈可按 F 調查 |
| [IntroDemo](../Assets/Scenes/IntroDemo.unity) | Canvas 走廊角色／(−800, −200) | 走速 350、起跳 650、重力 1800，單位為 Canvas 座標。左右界 −820 至 820，地面 y = −200，跑步動畫 12 fps |

開場走廊與技能試驗場分別使用各自的角色配置。 [開場 Prefab](../Assets/Prefabs/OMDB_InteractiveIntro.prefab) · [試驗場 Loadout](../Assets/Settings/CharacterAbilities/WebPuzzleLoadout.asset)
