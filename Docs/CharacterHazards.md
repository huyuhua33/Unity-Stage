# 主角死亡動畫

Day1～Day5 的主角繼承共用 `Runner.prefab` 的死亡動畫。每個角色由自己的 `CharacterHazardResponse` 播放反應，由關卡控制器處理重生。

| 碰撞類型 | 主角反應 | 時長 |
| --- | --- | --- |
| Electricity | 觸電，包含原素材的骷髏閃現 | 0.88 秒 |
| BrokenGlass | 踩到碎玻璃，抬腳露出痛苦表情 | 1.49 秒 |
| Drown | 污水裡掙扎、冒泡 | 1.63 秒 |
| Fall | 下墜，維持滯空姿勢 | 1.49 秒 |
| Generic、Train、Bin | 往前撲倒，停在倒地姿勢 | 1.49 秒 |

觸電、踩玻璃和溺水各使用八張原始畫格，沿用參考 GIF 的逐格時間。正式圖檔在 `Assets/Art/Characters/Protagonist`，溺水來源是 `Assets/Import/角色/主角/Drown` 的原色版。下墜沿用跳躍的第 5～7 格，撲倒沿用醉倒的前五格。

`Runner.controller` 的 `Hazard` 整數參數依序為 0 正常、1 觸電、2 踩玻璃、3 下墜、4 撲倒、5 溺水。正常移動的轉場只在 `Hazard` 為 0 時生效。

受傷時立即中斷技能，暫停 Motor 與 Rigidbody2D 模擬，固定在受傷處播放。醉態操作與技能暫停。`RunnerAnimator` 預設等待死亡動畫播完。受傷 0.3 秒後重新按跳躍、喝酒、留身體或放屁鍵，可以結束等待。`LevelProgressController` 將角色重生至最近的檢查點，恢復操作並清除醉度與待處理的世界切換。

死亡流程鎖住出入口、一般的 R 重生和後續陷阱傷害。直接重設 Motor 或停用角色時會清理正在等待的流程。

Day3、Day4 每次往前或往回換房後有 0.5 秒可移動和跳躍的陷阱緩衝。持續接觸陷阱時，緩衝結束後觸發受傷。跌落和越界照常判定。

跌出關卡時會暫停物理並播放下墜動畫。動畫狀態無法播放時，使用 0.85 秒的跌落停頓。Day1／Day2 平常收起左側狀態說明，死亡時短暫顯示原因。第一關通風口與密道後階梯的連續踩踏預警分別為 1.5／1.1 秒，離開便取消預警。

死亡聲音在反應開始時透過共用 `death` FX cue 交給角色的 `CharacterAudioFx`。受傷入口另依原因播放補充音效、短暫降低配樂音量並震動鏡頭，接觸陷阱時加入 0.07 秒停格。詳見 [玩家音效 FX](Audio.md)。

第一關七個碎玻璃區與 Day2 十一個電流區使用各自的動畫。電流只有通電時觸發。倉庫的 3-2、3-4、3-5、3-7、3-8、3-10 共九個污水或液態污染區使用溺水動畫。倉庫垃圾、掛鉤和工廠廢棄物、齒輪使用一般撲倒。捷運的第三軌使用觸電，碎玻璃沿用踩踏動畫，列車和垃圾桶怪使用撲倒。

沒有動畫的致死機關由共用 `HazardOutline` 呈現紅色描邊及深色外緣，亮度可在暫停選單調整。描邊跟隨原圖和世界狀態。危險區若畫在背景裡，描邊沿判定範圍顯示。D1／D2 原接線、舊版畫面及 Play 驗證位於 `verification/hazard-outline/`。

D1 的碎玻璃、D3 和 D4 的靜態危險物使用同一個時鐘。描邊同步顯示 0.6 秒，再隱藏 0.6 秒，反覆交替。歷史驗證位於 `verification/d1-hazard-pulse/` 和 `verification/d3-hazard-blink/`。

逐格動畫與啟用中的 Animator 會略過描邊。燈管、落物、電線與鐵捲門靠各自的動畫提示。工廠 3-11、3-12、3-17 共用美術的廢棄物，透過 `Day3Danger` 綁定當前狀態顯示的 SpriteRenderer。

新增障礙物時，在 `LevelTrigger` 或 `Day3Danger` 選擇對應的 `Hazard` 類型。`LevelTrigger` 的 `Kind` 選 `Hazard`。其他關卡管理器也能呼叫 `response.TryReact(kind, respawnCallback)`，由自己的重生流程收尾。

**Over My Dead Body > Character > Install Death Animations** 可重建動畫並更新 Runner Prefab。執行前先停止 Play。倉庫與工廠的美術工具在重建時依各房的危險物圖像套用死因。

初版的素材來源、備份與 Play Mode 影像見 `verification/character-hazards/`。目前的 R 與重生時機由 `verification/project-organization/VerifyLevelProgress.cs` 驗證。
