# 主角死亡動畫

Day1～Day5 的主角繼承共用 `Runner.prefab` 的死亡動畫。每個角色由自己的 `CharacterHazardResponse` 播放反應，由關卡控制器處理重生。

| 碰撞類型 | 主角反應 | 素材原長 |
| --- | --- | --- |
| Electricity | 觸電，包含原素材的骷髏閃現 | 0.88 秒 |
| BrokenGlass | 踩到碎玻璃，抬腳露出痛苦表情 | 1.49 秒 |
| Drown | 污水裡掙扎、冒泡 | 1.63 秒 |
| Fall | 下墜，維持滯空姿勢 | 1.49 秒 |
| Generic、Train、Bin | 往前撲倒，停在倒地姿勢 | 1.49 秒 |

觸電、踩玻璃和溺水各使用八張原始畫格，沿用參考 GIF 的逐格時間。正式圖檔在 `Assets/Art/Characters/Protagonist`，溺水來源是 `Assets/Import/角色/主角/Drown` 的原色版。下墜沿用跳躍的第 5～7 格，撲倒沿用醉倒的前五格。

`Runner.controller` 的 `Hazard` 整數參數依序為 0 正常、1 觸電、2 踩玻璃、3 下墜、4 撲倒、5 溺水。正常移動的轉場只在 `Hazard` 為 0 時生效。

受傷後停 `respawnDelay`（0.2 秒）再重生（2026-12-04）：期間 Runner 隱藏、Motor 與 Rigidbody2D 暫停，`LevelProgressController.IsDying` 為真並忽略其他傷害；按 R 等任何重生會提早結束停頓。`RunnerAnimator.SpawnCorpse` 在受傷處生成 `DeathCorpse`：複製 Sprite、Animator Controller 與醉意配色，播完死因動畫後凍結最後一格，0.35 秒淡出並銷毀。替身沒有碰撞體，不影響關卡。死亡粒子在受傷當下於原處發出。`LevelProgressController` 將角色重生至最近的檢查點，恢復操作並清除醉度與待處理的世界切換。

死亡流程鎖住出入口、一般的 R 重生和後續陷阱傷害。直接重設 Motor 或停用角色時會清理正在等待的流程。

Day3、Day4 每次往前或往回換房後有 0.5 秒可移動和跳躍的陷阱緩衝。持續接觸陷阱時，緩衝結束後觸發受傷。跌落和越界照常判定。

跌出關卡時會暫停物理並播放下墜動畫。Day1／Day2 平常收起左側狀態說明，死亡時短暫顯示原因。第一關通風口與密道後階梯的連續踩踏預警分別為 1.5／1.1 秒，離開便取消預警。

死亡聲音在反應開始時透過共用 `death` FX cue 交給角色的 `CharacterAudioFx`。受傷入口另依原因播放補充音效、短暫降低配樂音量並震動鏡頭，接觸陷阱時加入 0.04 秒停格。詳見 [玩家音效 FX](Audio.md)。

第一關七個碎玻璃區與 Day2 十一個電流區使用各自的動畫。電流只有通電時觸發。倉庫的 3-2、3-4、3-5、3-7、3-8、3-10 共九個污水或液態污染區使用溺水動畫。倉庫垃圾、掛鉤和工廠廢棄物、齒輪使用一般撲倒。捷運的第三軌使用觸電，碎玻璃沿用踩踏動畫，列車和垃圾桶怪使用撲倒。

沒有動畫的致死機關由共用 `HazardOutline` 呈現珊瑚紅細線及外側柔光，亮度可在暫停選單調整。描邊跟隨原圖和世界狀態，會平滑地變亮、變暗。危險區若畫在背景裡，描邊沿判定範圍顯示。舊版接線與驗證位於 `verification/hazard-outline/`、`verification/d1-hazard-pulse/` 和 `verification/d3-hazard-blink/`。

逐格動畫與啟用中的 Animator 會略過描邊。燈管、落物、電線與鐵捲門靠各自的動畫提示。工廠 3-11、3-12、3-17 共用美術的廢棄物，透過 `Day3Danger` 綁定當前狀態顯示的 SpriteRenderer。

新增障礙物時，在 `LevelTrigger` 或 `Day3Danger` 選擇對應的 `Hazard` 類型。`LevelTrigger` 的 `Kind` 選 `Hazard`。其他關卡管理器也能呼叫 `response.TryReact(kind, respawnCallback)`，由自己的重生流程收尾。

**Over My Dead Body > Character > Install Death Animations** 可重建動畫並更新 Runner Prefab。執行前先停止 Play。倉庫與工廠的美術工具在重建時依各房的危險物圖像套用死因。

初版的素材來源、備份與 Play Mode 影像見 `verification/character-hazards/`。目前的 R 與重生時機由 `verification/project-organization/VerifyLevelProgress.cs` 驗證。
