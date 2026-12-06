# 共用清醒／酒醉與世界地形

所有正式遊玩場景共用 `CharacterAbilityController` 與角色的 `DrunkStatusManager`。角色是唯一的醉度來源，關卡、HUD、酒拾取物和技能都讀取同一份狀態，不在每關另外儲存一份清醒／酒醉布林值。

全域規則：碰到酒立即收集並更新角色；世界只延後視覺與地圖，五張遊玩場景均使用 0.8 秒世界延遲及 0.15 秒外框切換脈衝。D3 保留逐筆變化佇列，其他場景跟隨最新醉度。設定稽核及五場景 40 項 Play 驗證見 `verification/global-world-transition/`。

| 操作 | 效果 |
| --- | --- |
| E／碰觸酒 | 立即提高角色醉度；共用世界 0.8 秒後提交醉度 |
| K | 消耗一階醉度並放屁向上推進；世界倒數及空中皆可使用；共用世界在最後一次變更 0.8 秒後跟隨最新醉度 |
| J | 正式關卡僅 D3 開放醉影／留身體操作；D1／D2 不掛載此技能 |
| 重生／R | 取消技能、恢復重力與移動權，清醒並清除待處理的世界切換 |

角色醉度為 0 清醒、1 微醺、2 酒醉、3 大醉。各關醉度上限由角色 Loadout 決定。Day1～Day4 預設單跳，K 消耗酒量提供第二段上升，空中補酒後可立即再用。 [各關角色數值](LevelCharacters.md)

左上角的醉意圖示隨角色立即更新，畫面外框則在世界倒數或地形等待安全出現時顯示金色。D1／D2 的世界倒數與地形等待安全出現不阻擋收集酒、增加醉度或 K 放屁；只要未達上限，碰到下一瓶酒就立即收集並增加醉度，無須等待世界切換。只要還有醉度，空中也可再次放屁。受傷與動作控制權的限制仍有效，地形防夾仍依原規則處理。

每瓶酒在同一輪關卡只能收集一次。放屁消耗醉度、世界切回清醒、走回原處或切換房間後，酒瓶維持已收集狀態。死亡或按 R 重生會恢復酒瓶。

死亡時角色停 0.2 秒後重生，醉意圖示與外框恢復清醒；死亡動畫由原處的替身播完。詳見 [CharacterHazards.md](CharacterHazards.md)。

## 看得見的世界變化

Day1～Day4、JumpPractice、SkillSandbox 使用 [Gameplay HUD Prefab](../Assets/Prefabs/Presentation/Gameplay%20HUD.prefab)。Day1 只啟用醉意畫面效果。其他場景也顯示世界狀態細框和醉意圖示。劇情、情境教學和通關畫面各自依原流程出現。

- `DrunkScreenEffect` 隨角色當前醉度更新。醉度大於 0 時顯示彩色醉意邊框，並用 12% 不透明度的黑色遮罩略微壓暗場景。醉度歸零時立即恢復。效果位於細框、醉意圖示與選單下方。
- `WorldStateFeedback` 讀取已提交的 `WorldGrade` 和 `IsWorldPending`。清醒為青色，切換等待為金色，醉態為紫色。切換完成時外框在 0.15 秒內回到穩定亮度。可變地形仍以場景內輪廓提示實際出現與消失。
- `WorldStateFrame` 在 Canvas 的四個邊緣畫線，可在 Inspector 調整厚度。`WorldStateFeedback` 的 `Intensity` 控制外框與地形提示強度，`Reduced Motion` 保留靜態色彩。
- `DrunkMeter` 依照素材示意圖放在左上角，以 `MaximumGrade` 選擇一罐、兩罐或三罐的圖組，並按 `Grade` 切換空罐和已飲用狀態。Day2～Day4 顯示一罐。各張 Sprite 直接來自 `Assets/Import/醉意值`。
- 第二至第五天的簡單模式會在未啟用的可變地板上畫出淡色上緣，沿用青色清醒、紫色醉態。原有金色切換提示照常顯示，地形仍只在實際啟用後才有碰撞。簡單模式增加一瓶持酒上限，清醒與喝醉仍只有兩種世界。

## 已接入的關卡

| 場景 | 地形與角色行為 |
| --- | --- |
| Day1 | 密道使用 `前景通道未開／前景通道開`。遮罩蓋住整段，入口可通行。角色的碰撞框完全越過門框右緣時，`StageSecretTunnel` 移開遮罩與後段碰撞，離開或重生後復原。揭露時機與醉度無關。地板與天花板持續存在，通風口仍會崩落 |
| Day2 | 沿用匯入的正常／改變地形：三處路面升降與橋樑移位。共通的低層地面持續支撐角色，新增地面等待角色跳開後再出現；狀態內電線再次出現時立即通電，醉漢與阿彌陀佛姐由 `Day2RoadFollower` 跟隨實際啟用路面的高度 |
| Day3、Day4 | 兩關共用 `Day3Loadout`。J 留身體／收回，K 花一瓶酒放屁，每次醉度變更各自延遲 0.8 秒。Sober／Drunk 地形使用 BoxCollider2D 與 WorldStageObject 防夾，感應門另由身體與角色壓住感應區控制 |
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
5. 拖入 `Assets/Prefabs/Presentation/Gameplay HUD.prefab`。單角色場景會自動綁定同場景角色。多角色場景在根元件 `GameplayHud` 指定一次 `Character`，或在執行期呼叫 `BindTarget`。子元件透過 `CharacterChanged` 跟進重綁。新增醉度上限時，在 `DrunkMeter` 加入對應圖組，依醉度從 0 排到上限。

`LevelWorldState` 只負責接線，不持有第二份醉度。它會將子階層觀察物件綁到同場景唯一的角色，停用或重新綁定時清理舊訂閱。也可以明確呼叫：

```csharp
levelWorld.BindTarget(actor);
status.TrySetState(DrunkState.Drunk2);
bool usable = actor.CanUseSkill("drunk-shadow", out string reason);
```

同一個角色的狀態控制都必須經過管理器或能力控制器，遵守各關設定的世界切換時間、技能鎖定與防夾規則。`Day3Room.SetDrunk` 也已改為轉送共用狀態請求。

## 編輯與驗證

**Over My Dead Body > World State > Connect All Gameplay Scenes** 檢查五個遊玩場景，補上缺少的共用 HUD，以及場景中 `LevelWorldState` 缺少的角色參照。Day2 與 Day3 的建立工具沿用相同的 HUD Prefab。執行整合選單前請儲存場景並停止 Play。

[VerifyWorldFeedback.cs](../verification/world-feedback/VerifyWorldFeedback.cs) 的 `Audit` 檢查六個場景的 Prefab、角色參照和顯示設定。`Run` 在 Play Mode 核對醉意邊框與暗化效果、Day1 的顯示設定、換角、醉度圖示、世界狀態細框、地形防夾與 Day3 排程。早期世界整合及備份在 `verification/world-states`。
