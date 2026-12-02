# 主角觸電與碎玻璃死亡

共用 `Assets/Prefabs/Runner.prefab` 包含 `CharacterHazardResponse`，五個遊玩場景直接繼承相同設定。這是每個角色自己的受傷狀態，與原本的清醒／酒醉狀態一起運作。

| 碰撞類型 | 主角反應 | 時長 |
| --- | --- | --- |
| Electricity | 觸電，包含原素材的骷髏閃現 | 0.88 秒 |
| BrokenGlass | 踩踏、死亡表情與最後停留動作 | 1.49 秒 |
| Generic | 一般陷阱共用碎玻璃的死亡動畫，狀態說明顯示受傷 | 1.49 秒 |
| Fall | 共用預設死亡動畫，狀態說明顯示失足墜落 | 1.49 秒 |

兩組動畫各使用使用者提供的八張影格，保留 512 × 512 畫布、100 PPU、中央 pivot、影格註冊位置與參考 GIF 的逐格時間，沒有重畫或拉伸。原始檔留在 Import，正式使用圖檔分別在 `Assets/Art/Characters/Protagonist/Electrocute` 與 `GlassDeath`。

`Runner.controller` 的 `Hazard` 整數參數為 0 正常、1 觸電、2 預設死亡動畫。觸電和預設死亡分別使用 `Electrocuted` 與 `Glass Death` 狀態。空中 Any State 轉場只在正常時生效，因此不會蓋過死亡動畫。

受傷時立即中斷技能，暫停 Motor 與 Rigidbody2D 模擬，固定在受傷處播放。醉態操作與技能暫停。`RunnerAnimator` 預設等待死亡動畫播完。受傷 0.3 秒後重新按跳躍、喝酒、留身體或放屁鍵，可以結束等待。`LevelProgressController` 將角色重生至最近的檢查點，恢復操作並清除醉度與待處理的世界切換。

死亡流程鎖住出入口、一般的 R 重生和後續陷阱傷害。直接重設 Motor 或停用角色時會清理正在等待的流程。

Day3、Day4 每次往前或往回換房後有 0.5 秒可移動和跳躍的陷阱緩衝。持續接觸陷阱時，緩衝結束後觸發受傷。跌落和越界照常判定。

跌出關卡時會暫停物理並播放預設動畫。動畫狀態無法播放時，使用 0.85 秒的跌落停頓。Day1／Day2 平常收起左側狀態說明，死亡時短暫顯示原因。第一關通風口與密道後階梯的連續踩踏預警分別為 1.5／1.1 秒，離開便取消預警。

死亡聲音在反應開始時透過共用 `death` FX cue 交給角色的 `CharacterAudioFx`。受傷入口另依原因播放補充音效、短暫降低配樂音量並震動鏡頭，接觸陷阱時加入 0.07 秒停格。詳見 [玩家音效 FX](Audio.md)。

目前已接上第一關七個碎玻璃區與 Day2 十一個電流區。Day3 的碎玻璃與光束也經由同一受傷入口觸發對應狀態。電流只有通電時觸發。醉漢、轉椅與掉落燈管使用 `Generic` 類型，接觸時播放預設死亡動畫。

D1／D2 的危險物件啟用 `LevelTrigger` 的 `Show Hazard Outline`，由共用呈現元件 `HazardOutline` 加上藍紫色碎玻璃描邊、金黃色電線描邊及深色外緣。描邊貼合原圖透明輪廓，跟隨移動、翻面及動畫；電線只在通電時顯示，斷電時收起。描邊不新增碰撞、不改變受傷或重生。D3 的危險元件與房間組合也會接入同一呈現；D1／D2 原接線、前後畫面及 Play 驗證位於 `verification/hazard-outline/`。

D1 另啟用 `Pulse Hazard Outline`：所有危險外框同步顯示 0.6 秒、完全隱藏 0.6 秒，反覆交替；原圖及碰撞持續存在。此選項預設關閉，D2 保留原本常駐描邊；驗證位於 `verification/d1-hazard-pulse/`。

D3 的碎玻璃／污染區與巡邏障礙物使用同步時鐘。D4 的 3-14、3-18、3-20 機器人外框跟隨逐格動畫。鐵捲門落下時只提示底緣，世界狀態隱藏的障礙物也會收起外框。房間組合只替 Hazard 類型接線。既有同步閃爍的驗證與畫面位於 `verification/d3-hazard-blink/`。

新增障礙物時，在 `Stage One Zone > Hazard` 下選擇 Electricity 或 Broken Glass；Kind 維持 Hazard。使用共用 Runner 即可。其他關卡管理器也能呼叫 `response.TryReact(kind, respawnCallback)`，由自己的重生流程收尾。不要另外改寫技能或醉態鎖定。

**Over My Dead Body > Character > Install Hazard Reactions** 可重新建立動畫與既有場景接線。執行前儲存場景並停止 Play。Day2 與 Day3 建立工具也保留了對應障礙物類型，重建關卡後不會失去分類。

初版的素材來源、備份與 Play Mode 影像見 `verification/character-hazards/`。目前的 R 與重生時機由 `verification/project-organization/VerifyLevelProgress.cs` 驗證。
