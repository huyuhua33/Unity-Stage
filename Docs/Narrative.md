# 觸發、對話與動畫序列

使用選單 `Over My Dead Body → Narrative → Play Dialogue Demo` 試玩 `Assets/Scenes/DialogueDemo.unity`：出生點會自動對話，第一句之後播放路燈閃爍 Timeline，再繼續後兩句。此入口會暫時指定範例啟動場景，避免專案正常 Play 固定從 Opening 開始；停止後恢復原本的開場政策。A／D 移動、Space 跳躍；走到右側路燈附近，按 F（手把北鍵）可重複調查。範例文字是可替換的示範內容。

Enter、Space、滑鼠左鍵、手把南鍵：先顯示目前頁面的完整文字，再按一次換頁／換句。Esc、手把東鍵：取消。互動使用 F，避免與既有 E 醉度操作衝突。

## 資產與職責

| 元件／資產 | 責任與狀態 |
| --- | --- |
| `NarrativeSequence` | ScriptableObject；唯讀共用步驟設定，包含 Dialogue、Delay、Cue。每句有穩定 `lineId`、說話者與預設文字 |
| `NarrativePlayer` | 場景內的序列執行者；保存步驟索引、計時、等待 cue 與角色控制權，沒有全域 singleton，也不跨場景保留 |
| `NarrativeTrigger` | 2D 進入／互動條件、指定角色篩選、碰撞體集合、一次性完成標記；只在正常完成後消耗一次性觸發 |
| `DialogueView` | TMP 逐字顯示、固定字級分頁、顯示說話者與繼續箭頭；不持有關卡規則 |
| `NarrativeInput` | 對話繼續／取消及互動輸入發布；觸發器訂閱互動事件，角色的正常輸入仍由 `PlatformerInput` 發布 |
| `NarrativeAnimationBridge` | 場景 cue → Animator Trigger／PlayableDirector 綁定；Timeline 停止時回報相同 cue 完成 |

共用 Prefab：`Assets/Prefabs/Presentation/Narrative System.prefab`。共用資料：`Assets/Settings/Narrative/StreetArrival.asset`、`StreetInspect.asset`。範例動畫與 Timeline：`Assets/Animation/Narrative/StreetLight.anim`、`StreetLight.playable`。

對話使用 `Assets/Import/字體/內海字體/NaikaiFont-SemiBold.ttf` 產生的動態 TMP SDF 字體，實際 Semi Bold 字型、不額外合成粗體。本文固定 64px、`#FFFFFF`，關閉自動縮字；1920×1080 為 CanvasScaler 參考解析度，其他尺寸隨畫面縮放。長句自動分頁，字級不變。對話框從 `/Import/Intro 用圖片/Dialog.png` 擷取底部繪製區域，避開來源上方雜點；街景與箭頭也來自同一素材目錄。來源檔與原 GUID 保留。開場既有 Text 也同步套用相同字型、64px、白色，保留原本 DOTween 流程。

## 接到關卡

1. 在場景放入一份 `Narrative System` Prefab。
2. Create → Over My Dead Body → Narrative Sequence 建立對話資產，在 Steps 編輯內容。Dialogue 填 `lineId`、`speaker`、`text`；Delay 填秒數；Cue 填穩定事件名稱。
3. 區域物件加 `NarrativeTrigger` 與 `BoxCollider2D`，Collider 勾選 Is Trigger，指向同場景的 Player 與對話資產。
4. Activation 選 On Enter 或 Interact；Once 控制是否僅正常完成一次，Required Actor 可限定角色。Interaction Prompt 可指定提示物件；`ResetTrigger()` 可由關卡重玩事件重設。
5. 角色必須有 Rigidbody2D 與 `PlatformerMotor`，碰撞圖層也要允許接觸。共用 Runner Prefab 已符合需求。

播放時 `TryAcquireMotion` 與技能／飛行協調，控制權被占用會拒絕啟動，不消耗觸發。成功取得後暫停該角色的 `PlatformerInput`，避免對話按鍵同時跳躍或施展技能；不改變世界的 TimeScale。正常完成、取消、角色重生、角色／Player／觸發器停用都釋放控制權與訂閱，恢復原先輸入啟用狀態。不同碰撞體重疊不會重複啟動；自動進入被忙碌序列拒絕時，需重新進入，互動模式則可等候後再按 F。

正式 Intro、Day1、Day2 已接入文件劇情；尚未加入選項分支或跨存檔已讀紀錄。`HasCompleted` 是本次場景實例的狀態，重載場景會重置；`ResolveText(lineId, fallback)` 可接未來的翻譯表。

## 文件劇情與正式觸發

來源為 [劇情 Google 文件](https://docs.google.com/document/d/1wMPNHDLEWhix77B8xtf9WIYeQPOjrIcKY_AsSl3X-YA)。保留 26 句引號台詞與念佛重複次數；開場最後一句依試玩回饋更新為「咦？奇怪⋯⋯」。擷取版本、原段落索引與來源 revision 保存在 `verification/story-dialogue/source-document.json`；可編輯資料為 `Assets/Settings/Narrative/Story/story-script.json`，每句 `story.<段落索引>` 可回查原稿。

| 正式事件 | 實際接線 |
| --- | --- |
| Intro 首次開場 | 四句資料接到既有三個鏡頭；第三鏡頭先顯示送出資料的台詞，再顯示奇怪的台詞，之後沿用眨眼、黑畫面與標題 |
| Day1 進入 | 三句醒來台詞 → 自動向玻璃前走 0.55 單位 → 驚嘆號 → 三句玻璃警告 → 恢復操作；跳躍沿用場景按鍵提示，不另開教學對話框 |
| Day1 密道內部 | 入口 `Secret Tunnel Reveal` 只負責揭開密道；角色的完整碰撞體進入獨立 `Tunnel Dialogue Trigger` 後，才請求密道兩句對話 |
| Day1 打牌者逃跑 | 觀察 `TunnelCardPlayers.HasTriggered`，逃跑動畫照常運作，同時接續三句對話 |
| Day2 進入 | 兩句出公司台詞與喝酒動畫；此演出不額外改變醉度 |
| Day2 首次撿酒 | 綁定地上的 `Beer 01.IsTaken`；疑問台詞 → 縮放鏡頭並透過現有一階技能施放真實放屁 → 等待實際落地 → 後續兩句 → J 技能提示 |
| Day2 第一次改變地形 | 玩家在第一段可變路面附近、相機穩定且畫面內實際觀察到 `WorldStageObject.Content` 切換後，等待 0.8 秒才請求道路台詞；畫面外的切換不觸發。原三秒世界延遲、防夾與二階上限保留 |
| Day2 NPC 碰撞 | 醉漢、阿彌陀佛姐依既有關卡進度回到檢查點，同時顯示不鎖操作、會自動分頁的短台詞；阿彌陀佛姐仍循環顯示原稿指定泡泡 |

文件一處要求 NPC 不再開啟阻擋流程的對話，後面又列出碰撞台詞，因此採用自動消失／分頁的 `NarrativeCaption`。長串念佛仍完整保留。新的阻擋式對話開始時收起舊教學提示，避免重疊。

試玩調整將 Day1／Day2 的對話框統一為 Intro 繪製區域的 202px 高度（1920×1080 參考畫布），文字依字形垂直置中；J 教學文字為「J　施放技能」。開場最後一句顯示後才開始閉眼。兩關收起常駐目標、操作說明與角色技能狀態表，只在受傷／墜落時短暫顯示死亡原因。`PlaytestFeedbackUpdate.Apply()` 更新既有 Prefab 並重新接線；`Install Document Story` 也保留場景配置。驗證入口為 `verification/playtest-feedback/VerifyFeedback.cs`。

`LevelNarrative` 只持有當前場景的請求佇列與完成標記，`Day1Narrative`／`Day2Narrative` 讀取各自關卡的真實條件。完成的劇情在檢查點重生後不重複；R 全關重玩會透過 `LevelProgressController.Restarted` 重新啟用進場劇情。取消未完成的區域對話後，須離開並重新觸發，不會每影格強制重開。

`NarrativeCharacterCues` 負責走路、驚嘆號、喝酒及首次放屁演出。施展技能時透過 `NarrativePlayer.TryYieldMotion(cue)` 暫時交還移動權給正常能力控制器，結束後取回；對話輸入仍保持暫停。取消、停用與重生會清理自己啟動的技能、鏡頭縮放與驚嘆號。第一關起步點向左略移，留出原平台上的演出距離；玻璃與地形未搬移。

使用 `Over My Dead Body → Narrative → Install Document Story` 可重新將 JSON 同步到專屬的 `.asset`，保留 GUID，並接回現有場景物件。此工具不重建關卡地形；完整重建關卡或開場 Prefab 後，請重新執行此接線工具。已開啟且未儲存的場景會拒絕覆寫。Day3 未出現在來源文件中，沒有新增其劇情。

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

工具選單 `Over My Dead Body/Narrative/Create System and Demo` 只建立缺少的系統 Prefab、字體、範例資料與場景，不覆寫已編輯內容；同步既有開場字型時跳過已開啟且未儲存的場景。

`verification/narrative/VerifyNarrative.cs` 提供 Audit、Prepare、Run、Restore；Run 需在 DialogueDemo Play Mode。報告包含實際影格範圍，涵蓋碰撞啟動、互動、一次性／重複、控制權、逐字／分頁、Timeline 等待、外部 cue、停用／重生清理與合成手把輸入。未涵蓋實體鍵盤／滑鼠的桌面焦點與完整關卡通關。
