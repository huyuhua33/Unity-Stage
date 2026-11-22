# 共用清醒／酒醉與世界地形

所有正式遊玩場景共用 `CharacterAbilityController` 與角色的 `DrunkStatusManager`。角色是唯一的醉度來源，關卡、HUD、酒拾取物和技能都讀取同一份狀態，不在每關另外儲存一份清醒／酒醉布林值。

全域規則：碰到酒立即收集並更新角色；世界只延後視覺與地圖，五張遊玩場景均使用 0.8 秒世界延遲及 0.15 秒切換光效。D3 保留逐筆變化佇列，其他場景跟隨最新醉度。設定稽核及五場景 40 項 Play 驗證見 `verification/global-world-transition/`。

| 操作 | 效果 |
| --- | --- |
| E／碰觸酒 | 立即提高角色醉度；共用世界 0.8 秒後提交醉度 |
| K | 消耗一階醉度並放屁向上推進；世界倒數及空中皆可使用；共用世界在最後一次變更 0.8 秒後跟隨最新醉度 |
| J | 正式關卡僅 D3 開放醉影／留身體操作；D1／D2 不掛載此技能 |
| 重生／R | 取消技能、恢復重力與移動權，清醒並清除待處理的世界切換 |

角色醉度為 0 清醒、1 微醺、2 酒醉、3 大醉。各關上限由 loadout 設定：Day2 保留 2，影片版 Day3 為 1，其餘共用 Runner 場景為 3；上限只影響開放階數，不改變各階的技能順序。Day3 使用單跳，K 僅降低醉度；其他場景保留原本二段跳。Day3 的 B 留身體／收回與獨立 0.8 秒佇列規則見 [Day3 關卡指南](Day3.md)。

共用 HUD 分別顯示「角色」與「世界」，因此等待 0.8 秒時可以看出兩者不同；新地形尚未安全出現時仍顯示「切換中」。D1／D2 的世界倒數與地形等待安全出現不阻擋收集酒、增加醉度或 K 放屁；只要未達上限，碰到下一瓶酒就立即收集並增加醉度，無須等待世界切換。只要還有醉度，空中也可再次放屁。受傷與動作控制權的限制仍有效，地形防夾仍依原規則處理。

每瓶酒在同一輪關卡只能收集一次。放屁消耗醉度、世界切回清醒、走回原處或切換房間後，酒瓶維持已收集狀態。死亡重生或按 R 重來會恢復酒瓶。

觸電與踩碎玻璃死亡時，角色列會暫時顯示對應受傷狀態，拒絕醉態操作與技能；動畫播完重生後恢復清醒。詳見 [CharacterHazards.md](CharacterHazards.md)。

## 看得見的世界變化

五個遊玩場景現在使用同一個 `WorldStateFeedback` 呈現元件：Day1、Day2、JumpPractice、SkillSandbox 由共用 `Character State HUD.prefab` 繼承，影片版 Day3 則接在既有的獨立 HUD 上，避開收集數的位置。

- 右上角常駐顯示目前**世界**的清醒／微醺／酒醉／大醉狀態。角色喝酒後，提示會先顯示「世界即將改變」；所有關卡使用 0.8 秒延遲，切換脈衝在 0.15 秒內淡出。
- 世界正式切換時播放一次短暫色彩脈衝，酒醉世界保留紫色視野與邊框，恢復清醒後回到原色。這只影響呈現，不移動相機或改變角色操作。
- 可變地形以輪廓標出：清醒地形為青色、酒醉地形為紫色；等待期間為金色。新地形實際出現時輪廓會短暫加亮，消失處留下迅速淡出的輪廓，方便比較路徑差異。僅在相機附近建立輪廓，沿用現有 BoxCollider2D 的形狀，不新增碰撞。
- 防夾延後時顯示「地形等待安全出現」，角色離開後才顯示切換完成。Day3 仍讀取已提交的 `WorldGrade` 與真正的待處理狀態，身體返回後的下一筆排程不會被誤認為完成。

Day1 與 JumpPractice 沒有另繪的酒醉地形，使用色調、邊框與視野切換提示；Day1 密道仍由接觸揭開。此調整沒有新增平台、改變地形尺寸或通關路線。

效果參數在共用 HUD Prefab／Day3 HUD 的 `WorldStateFeedback`：`Intensity` 控制強度（0 關閉）；`Reduced Motion` 關閉脈衝、輪廓擴張與邊框呼吸，保留文字與靜態色彩；`Top Inset` 調整右上角提示的垂直位置。現有關卡建立器重建 HUD 時也會保留此元件的預設接線。

驗證入口為 `verification/world-feedback/VerifyWorldFeedback.cs`，實際截圖與 Play 模式報告保存在相同目錄。此驗證會載入五個場景並操作測試角色，請在可重啟的 Play 工作階段執行。

## 已接入的關卡

| 場景 | 地形與角色行為 |
| --- | --- |
| Day1 | 密道使用 `前景通道未開／前景通道開`，由 `StageSecretTunnel` 的 2D 感應區控制：角色碰觸時揭開、離開後隱藏；與醉度無關。地板與天花板持續存在，通風口仍會崩落 |
| Day2 | 沿用匯入的正常／改變地形：三處路面升降與橋樑移位。共通的低層地面持續支撐角色，新增地面等待角色跳開後再出現；狀態內電線再次出現時立即通電，醉漢與阿彌陀佛姐由 `Day2RoadFollower` 跟隨實際啟用路面的高度 |
| Day3 | 二十間房使用同一角色狀態；一階 J 放屁、B 留身體／返回酒瓶，每次醉度變更各自延遲 0.8 秒。Sober／Drunk 地形使用 BoxCollider2D 與 WorldStageObject 防夾；感應門另由身體與角色壓住感應區控制 |
| JumpPractice | 共用醉度、技能限制、狀態 HUD 與重生重置；此練習場沒有另外繪製的酒醉地形 |
| SkillSandbox | 共用醉度、技能與原有酒醉地形，原本的狀態按鈕和技能測試仍可使用 |

## 技能資格

D1／D2 的 K 每次直接消耗一階醉度並放屁；清醒時不再產生推力或放屁動畫。收集酒／E 增加醉度與 K 降低醉度都會立即更新角色，並更新共用世界的目標與 0.8 秒計時，世界倒數不再阻擋增加醉度。空中連續放屁仍受剩餘醉度限制，地形防夾仍由 `WorldStageObject` 負責。正式關卡的醉影只保留於 D3；試驗場的共用 `DrunkShadow.asset` 為獨立測試配置。

`CharacterAbilityController.CanUseSkill(id, out reason)` 是不修改狀態的查詢，與 `TryUseSkill` 使用同一套規則。新增技能仍放在角色的 `CharacterLoadout`，動作由 `SequenceSkillDefinition` 資產組合，不需要在每個關卡重寫技能。

## 接到新關卡

1. 使用共用 `Assets/Prefabs/Runner.prefab`，保留角色的能力控制器、醉態管理器；各關 loadout 設定於場景實例。
2. 在地圖根物件加入 `LevelWorldState`，將正常／改變地形放在其子階層。
3. 每個狀態使用常駐的 `WorldStageObject` 觀察物件，`Content` 指向另一個子物件。清醒範圍設 0～0，酒醉範圍設 1～3。
4. 同時放入對應圖面與碰撞。共通的支撐地面放在兩種狀態之外；會出現的可變碰撞使用 BoxCollider2D／CapsuleCollider2D，才能安全檢查是否被角色占用。
5. 拖入 `Assets/Prefabs/Abilities/Character State HUD.prefab`。單角色場景會自動找到同場景角色；多角色或特殊載入流程請明確指定 Target。

`LevelWorldState` 只負責接線，不持有第二份醉度。它會將子階層觀察物件綁到同場景唯一的角色，停用或重新綁定時清理舊訂閱。也可以明確呼叫：

```csharp
levelWorld.BindTarget(actor);
status.TrySetState(DrunkState.Drunk2);
bool usable = actor.CanUseSkill("drunk-shadow", out string reason);
```

同一個角色的狀態控制都必須經過管理器或能力控制器，遵守各關設定的世界切換時間、技能鎖定與防夾規則。`Day3Room.SetDrunk` 也已改為轉送共用狀態請求。

## 編輯與驗證

**Over My Dead Body > World State > Connect All Gameplay Scenes** 可接入現有五個遊玩場景。Day2 與 Day3 的建立工具也已加入相同接線，重建不會失去世界切換。執行此整合選單前請儲存場景並停止 Play。

驗證資料在 `verification/world-states`，包含五場景的角色／技能／世界切換測試、第一關密道防夾與整合前備份。原有 46 項能力架構檢查亦已通過。清醒與酒醉是執行期狀態，不會寫回共用 ScriptableObject 資產。
