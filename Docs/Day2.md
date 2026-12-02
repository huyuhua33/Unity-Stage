# Day2 · 夜歸街道

用 Unity 6000.5.5f1 開啟 `Assets/Scenes/Day2.unity`，按 Play 並點一下 Game 視窗。場景已加入 Build Profiles，位於 Day1 後方。這是一個可直接遊玩的第二關場景。

## 操作與規則

正式場景已接入文件的進場喝酒、第一瓶酒與互動放屁教學、首次變動路面的對話。首次碰到 `Beer 01` 會聚焦角色，播放喝酒、身體變化及用力演出，再停下等待新按一次放屁鍵，預設為 K。按下時扣掉 1 瓶，播放放屁動畫並顯示「消耗 1 瓶酒」。這次教學暫時引導飛行，透過真實碰撞落到 `Training Left` 平台後拉回鏡頭。後續對話以置中的放屁技能圖卡收尾，確認後恢復操作。提前按鍵不會被保留。

兩個 NPC 都在移動身體上配置接觸重生與不鎖操作的短台詞；阿彌陀佛姐場景實例的泡泡使用內海 Semi Bold、64px、白字與深藍底，仍保留原本的循環節奏。這些是 Day2 場景接線，來源 NPC Prefab 的通用外觀未覆寫。詳見 [觸發與對話](Narrative.md)。

| 按鍵 | 行為 |
| --- | --- |
| A／D、←／→ | 移動 |
| 空白鍵、W、↑ | 地面單跳 |
| E | 喝酒，最多持有 1 瓶 |
| K | 消耗一瓶酒並向上放屁。空中補酒後可立即再用，首次撿酒教學使用相同按鍵 |
| R | 回到最近的檢查點，依重生規則重置機關及啤酒 |
| X | 從關卡起點重玩 |
| G | 共用無敵飛行；Shift 加速；在空曠處再按 G 恢復 |

啤酒碰觸後自動提高醉度。角色醉度立即改變，世界等待 **0.8 秒**才切換；左上角的一罐圖示立即更新，世界切換期間外框為金色。清醒使用原地形，微醺使用改變地形。新地面會等角色離開重疊區再出現，共通的低層地面持續支撐角色。

持有 1 瓶時，未收集的酒會留在原地。按 K 花掉後，空中也可以立即收集下一瓶，再按 K 推進。世界從最後一次醉度變更重新計時 0.8 秒，切換倒數和地形防夾期間同樣可拾取。Day2 的上限寫在關卡自己的 `Day2DrunkGrade.asset`，透過 `Day2Loadout` 套用。

電線顯示時持續通電，以 **14 fps** 播放匯入的八格動畫。各電線保有獨立相位，能隨世界切換的電線會與該段路面一起切換。撞到醉漢、碰到通電障礙或跌出畫面下方時，回到最近的房間檢查點；死亡會清醒並重置障礙。

## 關卡動線

整張街道為 **160 × 11.25** 單位，分成八個 **20 × 11.25** 房間。沿用 Day3 衍生的 `RoomCameraController`，跨相鄰房間平移 0.35 秒，重生直接切回目的房間。

| 區段 | 主要玩法 |
| --- | --- |
| 1 | 教學落在左平台，往右一步可補酒，再跳起按 K 越過高處電線 |
| 2 | 上西側推車前撿 `Beer 03`。從車上跳向高櫃，先按 K，再碰空中的 `Beer 04` 補酒，接第二次 K 登櫃 |
| 3 | 在入口撿 `Beer 05`，等醉態路面升起。起跳按 K 登上窄電箱，撿箱頂的 `Beer 06`。等醉態路面升起後通過長電線區，再用 K 登上橋前高台 |
| 4 | 上車前可補酒，搭車跳上移位後的醉態橋，再用放屁跳上東側高櫃 |
| 5 | 從東側高櫃落到商店前支架，登記檢查點。補酒後等醉漢走向右側，再起跳按 K 越過。等清醒路面回升後登上街尾支架 |
| 6 | 短電線兩側都能補酒，跨線後還有一瓶可用於街尾高台 |
| 7 | 搭推車分段越過兩條高處短電線，上車前可補一瓶酒 |
| 8 | 帶一瓶酒上推車，空手可在上車前撿 `Beer 18`。跳過棚架上方的小電線並落回推車。跳上棚架右側的細柱，再往終點櫃起跳按 K。空中撿 `Beer 12` 後再按 K，登櫃後從右側進入 Day3 |

後七個房間各有檢查點。四台推車使用共用 `ShuttlePlatform2D` 和單向平台碰撞，角色站在車上會一起移動，可由下方跳上。

2026-11-28 以 `Assets/Import/第二關` 的清醒／醉態原圖核對八段地圖。第 2、3、8 段移除後加的三個落腳架，沿用原圖的櫃體與細柱。單瓶路線使用既有推車和三瓶重新定位的酒，並以地面單跳與 K 完成跨越。

先前的兩瓶上限版本曾在 Unity Play Mode 從第一瓶教學開始，靠場景拾取、跳躍和推車通過七個檢查點並抵達出口。第四區檢查點有獨立補給，正式出口連到第三關。

2026-11-30 在電線持續通電的設定下，以 P 從首次撿酒教學通過八段並進入 Day3。另核對 11 個啟用中的電線傷害區皆在通電，畫面使用逐格素材提示危險。

2026-11-28 用 Unity Play Mode 分段核對第 2、3、8 段，關閉 `Unlimited Jumps`，使用實際推車、跳躍、酒瓶碰撞及 K。第 3 段驗證入口拾酒、趁斷電跨過長電線並抵達橋樑房間，第 8 段的櫃頂出口成功載入 Day3。2026-11-26 另有教學電線、東側短電線及醉態橋登櫃的分段驗證。

2026-11-29 以程式化輸入在 Unity Play Mode 從 D2 的起點連續通關。完成第一瓶酒的 K 教學，在 2-3 入口拾取 `Beer 05`，走完八個區段並依序登記七個檢查點，由正式出口進入 Day3 的 3-0。全程關閉 `Unlimited Jumps`，零死亡、零檢查點重生，酒量來自場景內的拾取物。

## 素材與 Prefab

所有圖像來自 `Assets/Import/第二關`，沒有另外生成美術。保留匯入資料，將工作用 PNG 整理到 `Assets/Art/Day2`：背景、中景按房間裁切，地面拆為固定與醉態區段，平台從前景分離，電線保留原動畫，啤酒與思考泡泡按用途縮小。使用 **64 PPU**，原圖 **40 px = 0.625 單位**；工作素材最大邊 1280 px，避免整張長圖被 Unity 縮小。

| 路徑 | 用途 |
| --- | --- |
| `Assets/Prefabs/Day2/Assemblies/Night Street.prefab` | 完整地圖，含八個巢狀房間 Prefab |
| `Assets/Prefabs/Day2/Rooms/` | 每個房間的背景、地形、道具、障礙及檢查點 |
| `Assets/Prefabs/Day2/Terrain/` | 地面碰撞、三處醉態路面與兩種橋樑位置 |
| `Assets/Prefabs/Day2/Hazards/` | 七類電線、招牌及棚架，共 11 個場景實例 |
| `Assets/Prefabs/Day2/Props/` | 手推車、橋、啤酒和 13 個原圖平台 |
| `Assets/Prefabs/Day2/Flow/` | 檢查點 |
| `Assets/Prefabs/Runner.prefab` | 共用主角；Day2Loadout 與顯示層級保留在 Day2 場景實例 |
| `Assets/Prefabs/NPCs/Drunk.prefab` | 醉漢，八格醉步、停頓與接觸障礙；依參考圖放在第五段商店旁 |
| `Assets/Prefabs/NPCs/Amitabha Sister.prefab` | 阿彌陀佛姐，八格騎車動畫及 3.75 單位往返；依參考圖放在第八段終點街道 |
| `Assets/Prefabs/Day2/Presentation/` | 共用相機配置與 HUD variant |
| `Assets/Settings/Day2/` | 佈局 JSON、Day2 loadout 與醉度上限 |

場景所有物件都屬於 Prefab 實例。角色、UI、世界觀察物件與復活事件的場景參照是實例 overrides；改位置請移動完整物件，避免圖面與碰撞分離。背景音樂由共用 `Background Music.prefab` 以 0.22 音量循環播放，舊的 `Street Music` 在場景中停用以免重複。各關共用設定見 [關卡音樂](Audio.md)。

兩個 NPC 都不會形成實體路障；醉漢的身體有障礙觸發區，撞到時會沿用 `LevelTrigger`／`LevelProgressController` 的清醒與檢查點重生流程，阿彌陀佛姐則維持街道角色。動畫使用原圖八格與參考 GIF 的每格 0.13 秒。共用 Prefab 位於 `Assets/Prefabs/NPCs`，可拖入其他關卡；原點是腳底，騎車的移動範圍為原點向右 3.75 單位。調整 `Animator > Speed` 可改播放與往返速度，動畫檔位於 `Assets/Animation/NPCs`。`Import/角色/主角/Fart` 是主角能力素材，沒有做成 NPC。

醉漢會慢慢走幾步、停頓再繼續，途中有短暫退步及轉向，身體保持輕微搖晃。以放置位置為中心，在左側 1.1 至右側 1.05 單位內移動；五段短步之間停頓 1.2～2.6 秒，以 20 秒循環重複。停下時固定腳步姿勢，避免原地踏步。全部節奏集中在 `Assets/Animation/NPCs/DrunkLoop.anim`：位置曲線控制走動與停留，圖格曲線控制踏步與休息，旋轉曲線控制搖晃。**NPCs > Update Drunk Movement** 可單獨更新此行為，完整重建 NPC 也會保留醉步。

醉漢的 `Visual` 同時包含 Kinematic `Rigidbody2D`、0.7 × 1.72 單位的 `BoxCollider2D` trigger 與 `LevelTrigger`。碰撞區跟著踏步及搖晃移動，沒有留在放置原點；Animator 使用 Fixed 更新並同步物理。等待他走向右側後，可從左邊跳過身體或登上平台避開。**NPCs > Update Drunk Contact** 可單獨更新碰撞配置，完整重建時亦會保留。

阿彌陀佛姐頭頂的「阿彌陀佛」泡泡會定時出現與消失：**顯示 2 秒、停頓 3 秒**後重複，出現與消失各有 0.15 秒淡化。已包含在 Prefab 的 `Visual > Speech Bubble`，使用獨立的 `AmitabhaSpeech.controller`，不與騎車週期綁定。泡泡隨騎車移動，轉向時文字保持正向；`Speech Text` 可改文字、字體與顏色，`Speech Bubble` 的本地位置可調高度，`Assets/Animation/NPCs/AmitabhaSpeechLoop.anim` 的透明度曲線可改說話與停頓時間。沿用現有思考泡泡圖與內海粗體，不攔截滑鼠輸入。**NPCs > Update Sister Speech Bubble** 可單獨更新這個 UI，完整重建 NPC 時也會保留此功能。

第二關起的可拾取酒使用共用工作圖 `Assets/Art/Props/Beer.png`。第二關目前有 18 瓶酒，每瓶在同一輪關卡可收集一次。死亡或按 R 重生時，所有酒瓶會恢復。

## 修改與重建

西側推車往返於 x = 22～30.25 單位。三瓶酒的位置寫在 `Layout.json` 的 `beers`，以原圖左下角為原點並使用像素座標。房間 Prefab 的酒瓶根節點和圖像、觸發區一併移動。

依 SC1／SC3／SC5 截圖將三處曾縮短的電線恢復至缺口原寬：`Training Wire`、`Raised Short Wire`、`East Street Wire` 的圖像寬度分別為 5.0／3.125／5.0 單位，傷害寬度為 4.9／3.025／4.9，保留原有小幅邊緣內縮。中心位置、高度、通電週期與世界狀態設定不變；SC3 右側長電線已是缺口全寬，維持原狀。建立器移除舊的普通跳躍縮短處理。儲存場景及目前 Play 同步更新，24 格動畫寬度核對通過；資料與截圖在 `verification/d2-wire-lengths/`。下方 2026-11-20 的三個短電線尺寸與普通跳躍通過記錄為歷史版本，不再代表此次拉長後的跨越距離。

第二次格線核對補齊原圖八段上方隔牆，保留各段下方開口；第二畫面 `West Cabinet` 的碰撞寬度修正為 440px，圖像與位置不動。`Layout.json` 的 `ceiling_walls` 與 `collision_width` 保存這些限制，Day2 建立器及素材準備工具會保留它們。固定牆體／地面 4,600 格取樣比對為零差異，108 項碰撞檢查通過，細節與範圍見 `verification/d2-reference-limits/`。

2026-11-22 依八房間灰色格線參考圖修正 13 個固定牆體／障礙（教學高台、機櫃、支架與窄柱）：碰撞由頂端 0.14 單位的單向薄片，改成涵蓋 `Layout.json` 中 `base` 到 `top` 的完整寬高，角色會被側面與底部阻擋。現有 Prefab 停用舊單向 Effector，建立器也改為產生完整實體碰撞。各物件的位置、圖像、酒、NPC、電線、推車與橋樑配置保留；推車與橋仍使用原有單向平台。備份、修正工具、逐障礙物理驗證與首次撿酒教學回歸資料位於 `verification/d2-solid-walls/`。

2026-11-20 的難度調整以當時的地面單跳為基準，跳高約 1.72 單位。`Training Wire`、`Raised Short Wire`、`East Street Wire` 的傷害寬度分別改為 2.00、2.10、2.15 單位，整個障礙一起縮放，圖面與碰撞保持一致。場景實例與 `Day2Builder.PlaceHazard` 都保留此設定；長電線、招牌與棚架仍沿用推車／世界切換路線。三個短障礙均以持續啟用傷害的狀態通過普通跳躍驗證；報告位於 `verification/level-difficulty/Day2-verification.json`，不是全關連續通關測試。

`Assets/Scripts/Editor/Stages/Day2Builder.cs` 提供 **Over My Dead Body > Day 2 > Build Day2 Scene**。先儲存目前場景並停止 Play；重建會依 `Assets/Settings/Day2/Layout.json` 覆寫 Day2 產生的 Prefab 與場景，請先保留想留下的手動修改。

2026-11-16 依新參考圖更新為 **10 個啤酒**，並將醉漢移到商店旁、騎車 NPC 移到終點附近。座標存於佈局 JSON 的 `beers` 與 `npcs`，以原圖左下角為原點、像素為單位；`scale` 是啤酒完整 Prefab 的比例。房間 Prefab 與場景同步更新，全部 10 個啤酒都接上重生重置事件；重新準備素材也會保留這兩組佈局資料。此次截圖、備份與實際拾取／NPC 碰撞驗證見 `verification/day2-reference/`。

若更換原始素材，從專案根目錄執行 `python verification/day2/prepare_assets.py`（需要 Pillow），再執行上述 Unity 選單。每個裁切的原檔、矩形與 SHA-256 記錄於 `verification/day2/asset-manifest.json`。

只更新 NPC 和酒圖時，先執行 `python -X utf8 verification/day2-npcs/prepare_assets.py`，再使用 **Over My Dead Body > NPCs > Build Prefabs and Update Day2**。此選單只新增尚未存在的 NPC 實例，保留其他場景配置；也會更新 Day2／Day3 酒的 Prefab。Day2 完整重建與 Day3 匯入器亦已接入共用酒圖，Day2 重建也會加入這兩個 NPC。NPC 素材與 Drive 逐檔比對記錄在 `verification/day2-npcs/source-verification.json`。

電線由 `Day2ElectricHazard` 負責通電與動畫；實際傷害沿用 `LevelTrigger`，關卡流程沿用 `LevelProgressController`，醉態地形沿用 `CharacterAbilityController`／`WorldStageObject`，推車與啤酒沿用 Day3 元件。地圖根的 `LevelWorldState` 統一接線，HUD 使用共用的 `Gameplay HUD.prefab`。各關共用規則與新關卡接入方式見 [共用世界狀態](WorldStates.md)。

驗證程式、報告與逐房間截圖位於 `verification/day2/`。
