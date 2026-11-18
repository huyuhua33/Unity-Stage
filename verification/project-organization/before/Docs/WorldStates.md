# 共用清醒／酒醉與世界地形

所有正式遊玩場景共用 `CharacterAbilityController` 與角色的 `DrunkStatusManager`。角色是唯一的醉度來源，關卡、HUD、酒拾取物和技能都讀取同一份狀態，不在每關另外儲存一份清醒／酒醉布林值。

| 操作 | 效果 |
| --- | --- |
| E／碰觸酒 | 立即提高角色醉度；三秒後提交世界醉度 |
| K | 立即降低角色醉度；三秒後恢復相應世界地形 |
| J | 依角色當下醉度選擇醉影動作；清醒時不能使用 |
| 重生／R | 取消技能、恢復重力與移動權，清醒並清除待處理的世界切換 |

角色醉度為 0 清醒、1 微醺、2 酒醉、3 大醉。各關上限由 loadout 設定：Day2 保留 2，影片版 Day3 為 1，其餘共用 Runner 場景為 3。Day3 使用單跳與 K 的清醒小跳，其他場景保留原本二段跳。Day3 的 J 留身體／收回與獨立三秒佇列規則見 [Day3 關卡指南](Day3.md)。

共用 HUD 分別顯示「角色」與「世界」，因此等待三秒時可以看出兩者不同；新地形尚未安全出現時仍顯示「切換中」。醉影標示「已解鎖」代表醉度條件已達成，實際執行仍會檢查頭頂空間、空中使用次數與移動控制權。

觸電與踩碎玻璃死亡時，角色列會暫時顯示對應受傷狀態，拒絕醉態操作與技能；動畫播完重生後恢復清醒。詳見 [CharacterHazards.md](CharacterHazards.md)。

## 已接入的關卡

| 場景 | 地形與角色行為 |
| --- | --- |
| Day1 | 密道使用 `前景通道未開／前景通道開`，由 `StageSecretTunnel` 的 2D 感應區控制：角色碰觸時揭開、離開後隱藏；與醉度無關。地板與天花板持續存在，通風口仍會崩落 |
| Day2 | 沿用匯入的正常／改變地形：三處路面升降與橋樑移位。共通的低層地面持續支撐角色，新增地面等待角色跳開後再出現 |
| Day3 | 二十間房使用同一角色狀態；一階醉度、留身體／返回酒瓶，每次變更各自延遲三秒。Sober／Drunk 地形使用 BoxCollider2D 與 WorldStageObject 防夾；感應門另由身體與角色壓住感應區控制 |
| JumpPractice | 共用醉度、技能限制、狀態 HUD 與重生重置；此練習場沒有另外繪製的酒醉地形 |
| SkillSandbox | 共用醉度、技能與原有酒醉地形，原本的狀態按鈕和技能測試仍可使用 |

## 技能資格

`DrunkShadow.asset` 依醉度選擇：1 階丟出、2 階衝刺後丟出、3 階升天後衝刺再丟出。清醒時拒絕使用，不會先取得角色移動權。技能不消耗醉度，每次離地限用一次，落地後恢復；舉起、衝刺及升天期間遵守原有醉度鎖定。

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

同一個角色的狀態控制都必須經過管理器或能力控制器，保留三秒切換、技能鎖定與防夾規則。`Day3Room.SetDrunk` 也已改為轉送共用狀態請求。

## 編輯與驗證

**Over My Dead Body > World State > Connect All Gameplay Scenes** 可接入現有五個遊玩場景。Day2 與 Day3 的建立工具也已加入相同接線，重建不會失去世界切換。執行此整合選單前請儲存場景並停止 Play。

驗證資料在 `verification/world-states`，包含五場景的角色／技能／世界切換測試、第一關密道防夾與整合前備份。原有 46 項能力架構檢查亦已通過。清醒與酒醉是執行期狀態，不會寫回共用 ScriptableObject 資產。
