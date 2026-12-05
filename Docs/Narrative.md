# 觸發、對話與動畫序列

使用選單 `Over My Dead Body → Narrative → Play Dialogue Demo` 試玩 `Assets/Scenes/DialogueDemo.unity`：出生點會自動對話，第一句之後播放路燈閃爍 Timeline，再繼續後兩句。此入口會暫時指定範例啟動場景，避免專案正常 Play 固定從 Opening 開始；停止後恢復原本的開場政策。A／D 移動、Space 跳躍；走到右側路燈附近，按 F（手把北鍵）可重複調查。範例文字是可替換的示範內容。

Enter、Space、滑鼠左鍵、手把南鍵：先顯示目前頁面的完整文字，再按一次換頁／換句。Esc、手把東鍵：取消。互動使用 F，避免與既有 E 醉度操作衝突。

## 資產與職責

| 元件／資產 | 責任與狀態 |
| --- | --- |
| `NarrativeSequence` | ScriptableObject，包含 Dialogue、Delay、Cue、Card。對話與圖卡使用穩定的 `lineId`、標頭與預設文字 |
| `NarrativePlayer` | 場景內的序列執行者；保存步驟索引、計時、等待 cue 與角色控制權，沒有全域 singleton，也不跨場景保留 |
| `NarrativeTrigger` | 2D 進入／互動條件、指定角色篩選、碰撞體集合、一次性完成標記；只在正常完成後消耗一次性觸發 |
| `DialogueView` | TMP 逐字或分拍顯示、固定字級分頁，以及說話者與繼續箭頭 |
| `NarrativeInput` | 對話繼續／取消及互動輸入發布；觸發器訂閱互動事件，角色的正常輸入仍由 `PlatformerInput` 發布 |
| `NarrativeAnimationBridge` | 場景 cue → Animator Trigger／PlayableDirector 綁定；Timeline 停止時回報相同 cue 完成 |

共用 Prefab：`Assets/Prefabs/Presentation/Narrative System.prefab`。共用資料：`Assets/Settings/Narrative/StreetArrival.asset`、`StreetInspect.asset`。範例動畫與 Timeline：`Assets/Animation/Narrative/StreetLight.anim`、`StreetLight.playable`。

對話使用 `Assets/Import/字體/內海字體/NaikaiFont-SemiBold.ttf` 產生的動態 TMP SDF 字體，實際 Semi Bold 字型、不額外合成粗體。本文固定 64px、`#FFFFFF`，關閉自動縮字；1920×1080 為 CanvasScaler 參考解析度，其他尺寸隨畫面縮放。長句自動分頁，字級不變。對話框從 `/Import/Intro 用圖片/Dialog.png` 擷取底部繪製區域，避開來源上方雜點；街景與箭頭也來自同一素材目錄。來源檔與原 GUID 保留。開場 Prefab 內嵌同一份 `Narrative System`，共用 `NarrativePlayer`、`DialogueView` 與 `NarrativeInput`；舊 Text、框與箭頭停用。

## 接到關卡

1. 在場景放入一份 `Narrative System` Prefab。
2. Create → Over My Dead Body → Narrative Sequence 建立對話資產，在 Steps 編輯內容。Dialogue 填 `lineId`、`speaker`、`text`；Delay 填秒數；Cue 填穩定事件名稱。
3. 區域物件加 `NarrativeTrigger` 與 `BoxCollider2D`，Collider 勾選 Is Trigger，指向同場景的 Player 與對話資產。
4. Activation 選 On Enter 或 Interact；Once 控制是否僅正常完成一次，Required Actor 可限定角色。Interaction Prompt 可指定提示物件；`ResetTrigger()` 可由關卡重玩事件重設。
5. 角色必須有 Rigidbody2D 與 `PlatformerMotor`，碰撞圖層也要允許接觸。共用 Runner Prefab 已符合需求。

播放時 `TryAcquireMotion` 與技能／飛行協調，控制權被占用會拒絕啟動，不消耗觸發。成功取得後暫停該角色的 `PlatformerInput`，避免對話按鍵同時跳躍或施展技能；不改變世界的 TimeScale。正常完成、取消、角色重生、角色／Player／觸發器停用都釋放控制權與訂閱，恢復原先輸入啟用狀態。不同碰撞體重疊不會重複啟動；自動進入被忙碌序列拒絕時，需重新進入，互動模式則可等候後再按 F。

正式 Intro、Day1、Day2 與 Day3 的 3-0 沿用同一套劇情系統。`HasCompleted` 記錄本次場景實例內的完成狀態，重載場景會重置。`ResolveText(lineId, fallback)` 可接翻譯表。

## 文件劇情與正式觸發

劇情來自 Google 文件。遊戲保留原稿的 26 句引號台詞，開場最後一句依試玩回饋更新為「咦？奇怪⋯⋯」，Day2 阿彌陀佛姐的碰撞台詞縮為六遍。擷取版本、原段落索引與來源 revision 保存在 `verification/story-dialogue/source-document.json`。可編輯資料為 `Assets/Settings/Narrative/Story/story-script.json`，每句 `story.<段落索引>` 可回查原稿。 [劇情 Google 文件](https://docs.google.com/document/d/1wMPNHDLEWhix77B8xtf9WIYeQPOjrIcKY_AsSl3X-YA)

| 正式事件 | 實際接線 |
| --- | --- |
| Intro 首次開場 | 四句透過共用播放器逐頁繼續；`intro.shot.1/2/3` cue 切換既有鏡頭，第三鏡頭顯示最後兩句；讀完並確認最後一句後，等待 `intro.blink` 完成再進入標題 |
| Day1 進入 | 鏡頭平滑聚焦、三句醒來台詞 → 自動向玻璃前走 0.55 單位 → 驚嘆號 → 三句玻璃警告 → 鏡頭拉回，恢復操作。跳躍沿用場景按鍵提示 |
| Day1 密道內部 | 入口 `Secret Tunnel Reveal` 只負責揭開密道；角色的完整碰撞體進入獨立 `Tunnel Dialogue Trigger` 後，才請求密道兩句對話 |
| Day1 打牌者逃跑 | 觀察 `TunnelCardPlayers.HasTriggered`，逃跑動畫照常運作，同時接續三句對話 |
| Day2 進入 | 兩句出公司台詞與喝酒動畫；此演出不額外改變醉度 |
| Day2 首次撿酒 | 綁定地上的 `Beer 01.IsTaken`。鏡頭平滑聚焦 → 疑問台詞 → 喝酒、身體變化、持續用力 → 等待玩家新按一次放屁鍵 → 飛上第一個 `Training Left` 平台 → 實際落地、鏡頭拉回 → 後續兩句 → 確認放屁技能圖卡 |
| Day2 第一次改變地形 | 玩家在第一段可變路面附近、相機穩定且畫面內實際觀察到 `WorldStageObject.Content` 切換後，等待 0.8 秒才請求道路台詞；畫面外的切換不觸發。世界延遲為 0.8 秒，持酒上限由 `Day2Loadout` 的醉度資產決定 |
| Day2 NPC 碰撞 | 醉漢、阿彌陀佛姐依既有關卡進度回到檢查點，同時顯示不鎖操作的短台詞。碰到阿彌陀佛姐時，接在吉姆台詞後的念佛只顯示一頁。頭頂泡泡循環顯示 |
| Day3 3-0 首次撿酒 | `day3.first-bottle` 由教學酒瓶的成功拾取觸發。鏡頭用 0.65 秒聚焦，跟著吉姆走到定位點。喝完酒會顯示目前裝置的留身體鍵。玩家按下後，吉姆才倒下並閃黑，鏡頭跟著他回到酒瓶。略過提示會保留手上的酒。畫面恢復後先留 0.55 秒看清吉姆與殘像，再顯示醒來台詞。確認技能圖卡後，鏡頭用 0.65 秒拉回房間全景 |

3-0 使用 `revealBeats` 指定每拍顯示的字數，`seconds` 指定拍間秒數。喘氣依序顯示「呼」和成對的「⋯⋯」，每拍相隔 0.28 秒。沉默的兩個「⋯」相隔 0.3 秒，繼續鍵在分拍結束後才可前進。Day3 醉倒演出和殘像圖卡都使用 `RunnerFall.anim` 的八格素材，最後一格也是身體平台的姿勢。Day2 放屁和 Day3 殘像圖卡各自循環播放技能動畫，沿用原本的逐格時間。

NPC 碰撞台詞使用會自動消失的 `NarrativeCaption`。新的阻擋式對話開始時收起舊教學提示，避免重疊。

試玩調整將 Day1／Day2 的一般對話框統一為 Intro 繪製區域的 202px 高度（1920×1080 參考畫布），文字依字形垂直置中。開場最後一句讀完並確認後才開始閉眼。Day1 隱藏常駐 HUD，Day2 顯示共用 HUD 的外框和醉意圖示。`PlaytestFeedbackUpdate.Apply()` 更新既有 Prefab 並重新接線。`Install Document Story` 也保留場景配置。驗證入口為 `verification/playtest-feedback/VerifyFeedback.cs`。

`LevelNarrative` 只持有當前場景的請求佇列與完成標記，`Day1Narrative`／`Day2Narrative` 讀取各自關卡的真實條件。按 R 回檢查點會保留已完成的劇情記錄。按 X 或從暫停選單重開會重新載入場景與進場劇情。取消未完成的區域對話後，須離開並重新觸發。

`NarrativeCharacterCues` 負責走路、驚嘆號與一般喝酒演出。`FirstDrinkTutorial` 負責第一次撿酒的教學暫態：讀取角色 `PlayerInput` 原有的 `Sober` 操作，依鍵盤／手把顯示目前綁定；提前按鍵、對話繼續鍵都不會跳過等待。Day2 現有配置使用 K 消耗一瓶酒並向上放屁，沒有 J 醉影技能，因此教學沿用正常 `CharacterAbilityController.HandleAction`，不另授予技能或複製醉度。

教學透過 `NarrativePlayer.TryYieldMotion` 交還移動權，完成正常放屁後以 `TryResumeMotion` 取得演出控制權。第一個平台比一般放屁升幅高，僅這次演出暫時降低重力並引導水平速度，沿用真實 Rigidbody2D 與平台碰撞，不傳送角色；確認落在指定平台頂面後恢復重力及房間鏡頭。取消、停用、重生均清理提示、用力動畫、角色圖像變形、重力與鏡頭。場景重玩重新啟用教學，完成後的普通重生保留已完成紀錄。

等待按鍵時沿用 `UI Key Hint.prefab` 的按下／放開 Sprite 動畫。鍵帽顯示目前的放屁綁定，鍵盤預設為 K。旁邊顯示「按一下」與「放屁！」。2026-11-30 在 Play Mode 核對等待時從暫停選單改鍵，恢復後鍵帽更新，新的按鍵會觸發放屁、花費酒量並落在原教學平台。動畫僅在等待階段顯示，按鍵後及取消時收起。

`Over My Dead Body → Narrative → Install First Drink Tutorial` 只接線現有 Day2 場景；完整 `Install Document Story` 也會保留這段教學。參數在 `Day2 Story > First Drink Tutorial`，可調聚焦、身體變化、用力與鏡頭拉回時間及落腳碰撞體。執行期與按鍵驗證、截圖位於 `verification/first-drink-tutorial/`；測試使用合成 Input System 鍵盤事件與真實拾取／落地碰撞，未涵蓋桌面實體鍵盤焦點或整關連續通關。

儲存 `Assets/Settings/Narrative/Story/story-script.json` 後，Editor 會自動同步到原有的 `.asset`，保留 GUID 與場景參照。專案載入及開始 Play 前也會同步。Play 期間儲存的修改會等到停止後套用，再次 Play 即可看到新內容。同步前會先驗證整份 JSON，資料有誤時保留既有對話資產，並在 Console 說明錯誤；開始 Play 前遇到錯誤會取消啟動。

`Over My Dead Body → Narrative → Sync Story JSON` 可手動同步台詞和說話者資料。新增劇情事件或變更 `stage`／`onEnter` 後，使用 `Install Document Story` 接回場景物件。`Install Day3 Story` 可單獨接線 3-0，拒絕覆寫開啟中且未儲存的場景。Day3 重建時也會從房間配置和 `story-script.json` 接回酒瓶及劇情。

`verification/story-dialogue/VerifyStoryDialogue.cs` 提供逐句 Audit、正式關卡 Play Mode Run 與 Editor 狀態恢復。碰撞驗證使用受控傳送到真實區域；NPC 提示測試暫停出口 Collider，以避免騎車角色靠近出口時同時觸發換場。它不代表完整連續通關或實體鍵盤焦點驗證。專案原有 TMP Examples HDRP 範例的三個未解 GUID 警告另列在架構報告中。

## 加入動畫與其他演出

密道的機制與對話使用兩個獨立 BoxCollider2D：`Secret Tunnel Reveal` 控制揭開封閉圖層與入口通行；`Day1 Story > Tunnel Dialogue Trigger` 只控制台詞。後者可直接用 Transform、Edit Collider、Size、Offset 調整位置與範圍，保持 `Is Trigger` 勾選。`Level Narrative Trigger > Full Actor Inside` 預設勾選，等待角色整個碰撞體都進入內部區域才請求 `day1.tunnel`。重跑安裝工具會保留已存在對話區的手動位置與尺寸。調整對話區不會改變揭開區、密道地板或封閉圖層。

在 Sequence 插入 Cue，例如 `street.light`；在場景的 `NarrativeAnimationBridge.Bindings` 新增同名綁定，指定 Animator／Animator Trigger 或 Timeline。資料資產不參照場景物件，能在多個關卡重用。

- Cue 未勾 Wait For Completion：發送後下一影格繼續。
- 勾選等待且綁 Timeline：使用非循環 Timeline；停止事件會自動呼叫 `CompleteCue(cue)`，繼續下一步。取消序列會停止由 bridge 啟動的 Timeline。
- 勾選等待且綁 Animator：動畫結束時以 Animation Event 呼叫 `NarrativeAnimationBridge.CompleteCue(string)`，傳入相同 cue。使用 Animation Event 時，把 bridge 放在 Animator 的同一物件；可有多個 bridge，各自只配置自己負責的 cue。
- 音效、鏡頭、門等可接 `NarrativePlayer.On Cue` 的 UnityEvent 或 `CueRequested` C# 事件。需要等待時完成後呼叫 `CompleteCue(cue)`；無接收者或未回報完成的等待 cue 會持續等待，作者必須接線，可用取消中止。
- Started、Completed、Cancelled 事件可供 HUD、鏡頭、機關觀察。序列取消時，額外接入的 Animator／自訂演出要自行透過 Cancelled 收回暫態；bridge 自動負責自己啟動的 Timeline。

## 建立與驗證

開場不再按固定秒數自動換句或跳到標題。Enter／Space／滑鼠左鍵／手把南鍵先揭露目前頁面，再按才換頁或換句；Esc／手把東鍵透過共用取消動作跳到標題，R 重播。鏡頭縮放與眨眼仍由 `IntroStage` 處理，對話進度、打字與輸入由共用系統持有。`IntroDemo` 的醒來台詞使用 `intro.preview` 序列，正式 Opening 仍透過原有 `onGameplay` 接到 Day1。

`Over My Dead Body → Narrative → Install Shared Intro Dialogue` 只更新開場 Prefab 的共用系統接線；重建開場與完整 `Install Document Story` 也會保留此配置。`verification/intro-shared-dialogue/VerifySharedIntro.cs` 提供安裝 Audit、25 項 Play Mode 檢查與 Editor 恢復；涵蓋四種合成輸入、分頁、等待演出、取消、重播、停用與正式 Day1 換場。實體裝置焦點與整關連續通關不在此驗證範圍。

工具選單 `Over My Dead Body/Narrative/Create System and Demo` 只建立缺少的系統 Prefab、字體、範例資料與場景，不覆寫已編輯內容；同步既有開場字型時跳過已開啟且未儲存的場景。

`verification/narrative/VerifyNarrative.cs` 提供 Audit、Prepare、Run、Restore；Run 需在 DialogueDemo Play Mode。報告包含實際影格範圍，涵蓋碰撞啟動、互動、一次性／重複、控制權、逐字／分頁、Timeline 等待、外部 cue、停用／重生清理與合成手把輸入。未涵蓋實體鍵盤／滑鼠的桌面焦點與完整關卡通關。
