# 角色技能與機制：Web → Unity

目前以 `overmydeadbody/prototype/game.html` 的 `chill-puzzle` 規則作為原型，實作在 Unity 6000.5.5f1 / Input System 1.19.0。

## 試用

開啟 `Assets/Scenes/SkillSandbox.unity`，按 Play。

- A／D 移動、Space 跳、E 升醉階、K 降醉階、J 使用當階技能。
- E 增加醉度；K 每次消耗一階醉度並放屁向上推進，人在空中或世界變換倒數中也可使用。
- 正式關卡 D1／D2 只使用 K 放屁，醉影僅在 D3 開放；試驗場保留 J 的分階技能測試配置。
- 醉階立即改變，紫色地形 0.8 秒後改變。世界切換期間也可立即收集酒、增加醉度或用 K 降低醉度；共用延遲世界會在最後一次醉度變更 0.8 秒後跟隨最新值。
- K 在空中可再次使用，每次消耗一階醉度；清醒時不產生放屁。受傷或移動權被其他動作持有時，仍遵守原本的操作限制。
- 畫面上的按鈕可以直接新增／移除醉影，包含在動作執行中移除。普通空中跳可從暫停選單開啟 `Unlimited Jumps` 作弊。
- 紙箱可被衝刺或升天破壞。「重來」會重置角色與紙箱。
- Play 時選取 Runner，`CharacterAbilityController` Inspector 可新增、移除、啟停技能／機制，或直接執行指定技能。

共用 `Assets/Prefabs/Runner.prefab` 透過各關 Loadout 決定技能。D1～D3 預設單跳，第二段上升由 K 消耗一階醉度或一瓶酒放屁提供，空中成功補酒後可立即再用。D1／D2 可按 E 喝酒，正式關卡的 J 醉影只在 D3 開放。試驗場的 `WebPuzzleLoadout` 保留獨立技能測試配置。 [各關角色數值](LevelCharacters.md)

D1 的 `RunnerLoadout` 與 D2 的 `Day2Loadout` 不掛載 J 醉影；其建立器也保留這項分工。D3 的醉影／留身體與世界變化佇列維持獨立配置。試驗場的 `WebPuzzleLoadout` 仍可測試共用分階技能，不改變正式關卡的開放範圍。

世界倒數與空中施放的驗證入口為 `verification/skill-availability/VerifyFartAvailability.cs`，涵蓋 K 在空中連續消耗醉度、最新醉度的 0.8 秒倒數、動畫重新播放、地形防夾、受傷與重置，並確認 D1／D2 未開放醉影。早期驗證報告中的「K 不產生推力」屬於調整前行為。

技能階序一致性檢查已通過 4 份 Loadout 與全部 5 張遊玩地圖；報告位於 `verification/skill-order/audit.json`。`verification/project-organization/VerifyPlayer.cs` 的 Play Mode 驗證也會逐張確認 J 施展同一個一階放屁、保留醉度且不產生身體；結果寫入同目錄的 `play-verification.json`。開場、示範與場景模板沒有模組化角色，會在報告中另列。

## Prefab 與醉態管理器

角色統一使用 `Assets/Prefabs/Runner.prefab`；各關的技能清單與移動設定存於場景實例。其餘技能資產在 `Assets/Prefabs/Abilities/`：

| Prefab | 用途 |
|---|---|
| `Assets/Prefabs/Runner.prefab` | 共用完整角色：移動、動畫、技能、FX 與已綁定自身的醉態管理器；試驗場使用 WebPuzzleLoadout 實例設定 |
| `DrunkStatusManager.prefab` | 場景控制器；將 `Target` 指向要管理的角色 |
| `AbilityFx.prefab` | 角色特效物件池，包含粒子、拖尾、8 個光環與 8 個殘影；由角色各自建立一次 |
| `FX_Throw.prefab` | 可單獨生成、播放一次的金色丟出粒子 |
| `FX_Charge.prefab` | 可單獨生成、播放一次的青色衝刺粒子 |
| `FX_Ascend.prefab` | 可單獨生成、播放一次的黃綠升天粒子 |

`DrunkStatusManager` 提供 `Sober / Drunk1 / Drunk2 / Drunk3` 命名狀態。它直接讀取同一個角色的醉階機制，不另外儲存一份醉階，也不是全域 singleton，因此可以同時管理多個角色。角色自身已附管理器；獨立管理器 Prefab 適合關卡機關或場景 UI 控制同一個角色。

Play mode 可在管理器 Inspector 選狀態、按套用，或使用試驗場的四個狀態按鈕。角色與世界狀態分別顯示，共用延遲世界保留 0.8 秒時間差；世界切換及地形防夾不阻擋角色增減醉度，技能動作的醉階鎖定仍會回傳 `false`。重複選擇目前狀態不會重啟倒數。起始醉階與最高開放階仍由 `DrunkGrade` 機制資產設定。

```csharp
using OverMyDeadBody.Abilities;

bool changed = statusManager.TrySetState(DrunkState.Drunk2);
DrunkState actorState = statusManager.CurrentState;
DrunkState worldState = statusManager.WorldState;
```

Unity UI Button／UnityEvent 可直接綁定 `SetSober()`、`SetDrunk1()`、`SetDrunk2()`、`SetDrunk3()`、`Increase()`、`Decrease()` 或 `SetState(int)`。`StateChanged` 與 `WorldStateChanged` 事件也可接 HUD 或其他角色表演。獨立管理器請明確指派 `Target`，或由程式呼叫 `BindTarget(actor)`；換目標與停用／重啟都會清理舊訂閱。

角色的連續 FX 現在實際從 `AbilityFx.prefab` 建立物件池，不再逐個程式建立渲染物件。`FX_*` 是獨立的單次粒子 Prefab，可直接調整其中的 ParticleSystem；角色的完整拖尾、殘影與事件參數仍由 `DefaultAbilityFx` Profile 控制。重跑安裝工具會保留已編輯的 Prefab。

## 分工

| 層 | 位置／型別 | 責任 |
|---|---|---|
| 輸入 | `PlatformerInput.ActionPressed` | 發送 Input Action 名稱，技能不直接讀按鍵 |
| 初始配置 | `CharacterLoadout` | 每個角色的初始技能與機制資產清單 |
| 角色狀態 | `CharacterAbilityController` | 持有技能、增減與啟停、獨占移動、落地次數、事件 |
| 技能定義 | `SkillDefinition` / `SequenceSkillDefinition` | 穩定 ID、輸入名稱、按醉階選取動作序列 |
| 動作定義 | `SkillActionDefinition` | 丟、衝、升天；可自行繼承新增動作，無須在控制器增加 switch |
| 機制定義 | `MechanicDefinition` | 醉階、延遲世界、二段跳；可自行繼承新增機制 |
| 執行狀態 | `SkillExecution` / `CharacterMechanic` | 每個角色各自建立，取消時 Dispose，不寫回共用 ScriptableObject |
| 世界接線 | `WorldStageObject` / `SkillImpactTarget` | 地形安全出現、技能碰撞接收與物件重置 |

所有預設資產在 `Assets/Settings/CharacterAbilities/`。參數、連段、按醉階解鎖的順序皆可在 Inspector 編輯。數值以 Web 的 64 px = 1 Unity unit 換算；例如丟的速度是 `(640, 960) / 64 = (10, 15)`，Unity 的 y 正方向朝上。

## 執行中增減

```csharp
using OverMyDeadBody.Abilities;

// actor 是目標角色的 CharacterAbilityController；資產由 Inspector 指派。
actor.GrantSkill(shadowSkill);
actor.TryUseSkill("drunk-shadow");
actor.SetSkillEnabled("drunk-shadow", false); // 正在執行時會取消並恢復重力與移動。
actor.RevokeSkill("drunk-shadow");

actor.AddMechanic(airJumpMechanic);
actor.SetMechanicEnabled("air-jump", false);
actor.RemoveMechanic("air-jump");

actor.HandleAction("Drink");
actor.HandleAction("Sober");
```

重複 ID 會回傳 `false`；同一個輸入名稱不會同時綁定兩個技能。機制的 `exclusiveChannel` 可以防止兩套醉階或兩個世界倒數同時接管同一個角色。資產的 ID 在遊戲執行中應保持不變。

停用角色時會取消正在執行的技能、解除輸入與機制事件訂閱；重新啟用會重建機制狀態，保留動態取得的技能清單與啟停設定。`PlatformerMotor.Respawn()` 會重置技能執行狀態、醉階與待處理的世界切換，但保留持有清單。這些狀態未寫入存檔。

## 新增技能與機制

簡單的新技能可直接建立 Sequence Skill 資產，組合現有動作，無須改 C#。若需要新動作，繼承 `SkillActionDefinition`，回傳新的 `SkillExecution`；在 `Tick` 推進、`Dispose` 清理，透過 `SkillContext` 使用同一個角色的 Rigidbody2D。控制器負責移動權限，不能另開一套 Update 驅動角色。

新的被動／世界規則繼承 `MechanicDefinition`，回傳 `CharacterMechanic`，實作需要的 `OnAdded`、`HandleAction`、`Tick`、`Reset`、`Dispose`。資產只放配置；計時器、訂閱、剩餘次數放在執行物件。

新 Input Action 加入現有 `Assets/Settings/InputSystem_Actions.inputactions` 的 Player map，然後填入技能的 `Input Action`。不用改 `PlatformerInput` 的按鍵 switch。預設另有可單獨取得的 `StandaloneThrow`、`StandaloneCharge`、`StandaloneAscend` 資產。

## 接到關卡

`WorldStageObject` 應放在常駐的觀察物件，`content` 指向另一個子物件。設定角色與可見醉階範圍；即將出現的實體與任何模擬中的 Rigidbody2D 重疊時，該物件獨立延後，其他物件照常切換。離開後自動出現。需要逐格延後時，每一格各放一個觀察物件。

安全檢查目前支援 BoxCollider2D 與 CapsuleCollider2D。Tilemap／Composite 等關卡碰撞需配置對應的逐格 BoxCollider2D 觀察物件；未支援的形狀會維持延後，避免直接夾住角色。

`SkillImpactTarget` 可配置會被衝刺／升天破壞的碰撞與圖像，也能繼承以實作保全擊退。它不會刪除物件，可呼叫 `Restore()` 重置。更換碰撞接收器不需要修改技能動作。

## 技能特效

共用 Runner 已接上獨立的 `CharacterAbilityFx` 元件。它接收技能／機制事件，呈現金色丟出爆發、青色衝刺拖尾、黃綠升天噴流、角色殘影、紫色醉階與世界切換光環，以及物件破壞火花。

`CharacterAudioFx` 接收同一套 FX cue，從同一份 `DefaultAbilityFx` Profile 播放聲音；跳躍、放屁、舉起／丟出、衝刺、升天、破壞、第三關留身體／收回與死亡均有共用音效設定。`FX_PlayerAudio.prefab` 保存音源設定，每個角色重用動作與死亡兩個聲道，所有遊玩地圖都透過共用 Runner 接入。管理與驗證方式見 [玩家音效 FX](Audio.md)。

`Assets/Settings/CharacterAbilities/DefaultAbilityFx.asset` 可調整各個 cue 的顏色、粒子量、速度、壽命、光環半徑、拖尾與殘影時間。角色元件可調整強度、關閉拖尾／殘影，或啟用 `Reduced Motion`。停用元件即可停止接收特效事件。

新增動作可呼叫 `context.PlayFx("your.cue", direction)`，或 `actor.RequestFx("your.cue", position, direction)`；再於 FX Profile 新增相同 cue 即可，不需要把渲染程式寫進技能邏輯。取消技能、重生、重設或停用 FX 會清除粒子與拖尾；再次啟用不會重複訂閱。固定池為 384 個粒子、8 個光環與 8 個殘影，使用獨立的特效亂數，不會消耗遊戲亂數狀態。

材質使用專案內 `Assets/Shaders/AbilityFx.shader` 的 URP 2D 相容 unlit pass。特效不更動角色碰撞、技能數值或遊戲時間比例。試驗場也提供 E／K／J 畫面按鈕，方便用滑鼠預覽。

清醒／酒醉已接到 Day1、Day2、Day3、JumpPractice 與 SkillSandbox。第一關密道由角色碰觸感應區揭開、離開後隱藏，與醉度無關；第二關使用既有正常／改變地形，Day3 的可變 Tilemap 碰撞亦已轉成支援防夾的格子 BoxCollider2D。共用管理器、HUD、接入新關卡與驗證方式見 [共用世界狀態](WorldStates.md)。Web 的十五間關卡、美術／醉影表演、玻璃免傷與保全 AI 並未在本次完整重製。

## 驗證與工具

- `Over My Dead Body > Abilities > Install Web Prototype Skills`：建立缺少的預設資產、接線 Runner 與 Input Actions。重複執行保留已編輯的技能參數，不覆蓋試驗場。
- `Over My Dead Body > Abilities > Verify Runtime Architecture`：在獨立暫存場景驗證動態增減、清理、角色狀態隔離、醉階時差與地形防夾。保留原本開啟的場景。
- 在試驗場 Play mode 使用 `Over My Dead Body > Abilities > Verify Input In Play Mode`：透過 Input System 的鍵盤事件驗證真正的 PlayerInput E／J 接線、設定的世界延遲、一階放屁推進與技能清理。這會暫時操作試驗場角色。
- 自動化可先建立 `Temp/CharacterAbilities.request`，待腳本匯入後執行同一個安裝與驗證流程，結果寫入 `Temp/CharacterAbilities.result.json`。
- Play mode 自動化可在進入 Play 前建立 `Temp/CharacterAbilities.play.request`，結果寫入 `Temp/CharacterAbilities.play.result.json`。

本次一階放屁調整通過 50 項架構檢查，包含技能分階、醉度與推力分離、第三關 K 不產生小跳，以及原有狀態與清理規則。主角 Play mode 驗證透過共用 Action 入口確認放屁推進、不消耗醉度、動畫逐格播放、空中限用、落地恢復、K 不播放放屁，以及受傷／重生清理；五個場景的共用角色設定亦通過檢查。Unity 編譯無錯誤，`.meta`／GUID／腳本引用檢查為 0 errors、0 warnings。驗證結束已返回 Day2 Edit Mode；本次未另作桌面鍵盤焦點試玩。

FX 的 Play mode 驗證另外涵蓋醉階、世界、放屁、衝刺、升天與破壞特效，以及取消／重生／元件啟停清理。會輸出實際渲染預覽 `verification/abilities-fx/fart.png`。

驗證不代表完整復刻 Web 的 240 Hz 通關路線；它確認模組契約與主要狀態行為。動畫、手感與既有場景路線仍需 Play mode 試玩。
