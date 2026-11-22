# 第三關 · 醉影與留下的身體

開啟 `Assets/Scenes/Day3.unity`，按 Play。此版本依 `day3-all.mov` 建立二十個房間，重用專案現有的主角、身體、啤酒、場景圖、推車、椅子、保全、紙箱、玻璃與音效。

| 操作 | 行為 |
| --- | --- |
| A／D、左右方向鍵 | 移動 |
| Space、W、上方向鍵 | 單次起跳 |
| 碰到啤酒 | 喝一口並記住返回位置 |
| J，微醺時 | 與其他地圖相同的一階放屁技能；向上推進，不消耗醉度 |
| J，清醒時 | 不可施展技能，與其他地圖相同 |
| B，微醺時 | 在腳下留下可站立的身體，返回最後喝到的酒瓶；消耗一階醉度 |
| B，清醒時 | 收回最後一具身體並返回它的酒瓶 |
| K | 降低一階醉度；屬於醉度控制，不施展技能或產生小跳 |
| R | 從第三關起點重來 |
| G、Shift | 無敵飛行與加速，供編輯檢查地圖 |

角色與世界共用現有 `CharacterAbilityController`／`DrunkStatusManager`。所有地圖的 J 都引用同一份 `DrunkShadow.asset`：一階放屁、二階衝→丟、三階升天→衝→丟。第三關的 `Day3Loadout` 保留一階醉度上限，因此 J 使用一階放屁；留身體／收回改成獨立 B 操作（手把西側按鈕），不佔用 J 的技能階序。每次醉度變更各自排入 0.8 秒延遲佇列；身體返回不會清掉世界倒數，死亡與進入下一間房則會重置。

身體是單向平台，也能壓住感應區、擋住光束，以及擋住巡邏者。感應區有人、身體或巡邏者時，青色橋出現、門打開；門重新關閉前會等待角色離開。離開後走回空瓶可收回對應身體。收回身體或切換房間後，喝過的酒瓶仍然是空的。死亡重生或按 R 重來會恢復所有酒瓶。雞尾酒先跟隨角色，安全落地後才計入收集數。

前五間使用既有完整場景圖；後續房間保留影片的格線構圖，物件使用現有美術。第 1～10 間以專案歷史資料 `d6dcd0417:prototype/chill-loop.json` 的第三天為基礎；第 11～20 間依影片畫面重建，是近似配置，不是原始關卡資料。影片後半段的精確時序與完整無傳送通關路線尚未驗證。

## 編輯位置

| 內容 | 位置 |
| --- | --- |
| 二十間房的 32 × 18 格配置、醉態覆蓋、出口 | `Assets/Settings/Day3/Day3Reference.json` |
| 房間 Prefab | `Assets/Prefabs/Day3/ReferenceRooms/` |
| 身體平台、酒瓶錨點 | `Assets/Prefabs/Day3/Body Platform.prefab`、`Anchor Bottle.prefab` |
| 技能與醉度規則 | `Assets/Settings/Day3/LeaveBody.asset`、`BottleLoop.asset`、`Day3Loadout.asset` |
| 執行期元件 | `Assets/Scripts/Runtime/Stages/Day3/` |
| 重建選單 | **Over My Dead Body > Day 3 > Build Video Reference Route** |

重建選單會覆寫第三關場景及 ReferenceRooms；請先備份手動調整。原本的 **Build Rooms and Scene** 是舊版匯入器，不會建立這二十間房。

地圖字元：`#` 實體地形、`=` 單向平台、`<`／`>` 輸送帶、`S` 彈跳沙發、`^` 碎玻璃、`F` 火焰、`f` 有地板的火焰、`C` 紙箱、`D` 酒瓶、`M` 推車、`R` 巡邏者、`H` 感應區、`G` 感應門、`g` 感應橋、`V` 光束、`L` 墜落物、`*` 雞尾酒、`P` 出生點。醉態覆蓋中的 `_` 代表移除原有地形。

## 驗證與還原

`verification/day3-reference/play-verification.json` 保留先前版本的 66 項檢查。現行 `verification/project-organization/VerifyDay3.cs` 與 `verification/day3-reference/VerifyDay3.cs` 會驗證共用 J 放屁、獨立 B 留身體／收回，以及身體支撐、0.8 秒時差、感應門防夾、光束遮擋、二十間房切換與出生點、相鄰相機平移、玻璃死亡、完成與重新開始。可由 Unity Pipeline 的 `script run` 在第三關 Play 模式執行；它會暫時操作角色。這些檢查不等於完整的連續通關。

鍵盤測試另保留舊版 `ProbeInput.cs`／`input-probe.json`，其中 J 產生身體的紀錄屬於改鍵前版本。現行主驗證使用與鍵盤相同的 `HandleAction("Shadow")` 驗證 J 放屁、`HandleAction("LeaveBody")` 驗證 B 留身體／收回，不將它宣稱為全程鍵盤試玩。手動試玩請先點 Game 視窗。

同資料夾的 `unity-room-*.png` 為實際渲染結果；`before/Assets/Scenes/Day3.unity` 與 `before/Assets/Prefabs/Day3/` 保留修改前版本。原有五個房間 Prefab 保留在 `Assets/Prefabs/Day3/Rooms/`。

Day3 已啟用於 Build Profiles。驗證結束後停止 Play 模式，還原臨時 Run In Background override；auto-tick 保留原本已啟用的狀態。
