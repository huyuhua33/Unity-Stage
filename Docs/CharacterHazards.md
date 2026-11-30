# 主角觸電與碎玻璃死亡

共用 `Assets/Prefabs/Runner.prefab` 包含 `CharacterHazardResponse`，五個遊玩場景直接繼承相同設定。這是每個角色自己的受傷狀態，與原本的清醒／酒醉狀態一起運作。

| 碰撞類型 | 主角反應 | 時長 |
| --- | --- | --- |
| Electricity | 觸電，包含原素材的骷髏閃現 | 0.88 秒 |
| BrokenGlass | 踩踏、死亡表情與最後停留動作 | 1.49 秒 |
| Generic | 沿用其他障礙物原有的立即重生行為 | 即時 |
| Fall | 顯示失足原因並暫停，再回到檢查點 | 0.85 秒 |

兩組動畫各使用使用者提供的八張影格，保留 512 × 512 畫布、100 PPU、中央 pivot、影格註冊位置與參考 GIF 的逐格時間，沒有重畫或拉伸。原始檔留在 Import，正式使用圖檔分別在 `Assets/Art/Characters/Protagonist/Electrocute` 與 `GlassDeath`。

`Runner.controller` 的 `Hazard` 整數參數為 0 正常、1 觸電、2 碎玻璃死亡。新增的 `Electrocuted` 與 `Glass Death` 是原生 Animator 狀態；原本走路、待機與空中動畫保留。空中 Any State 轉場只在正常時生效，因此不會蓋過死亡動畫。

受傷時立即中斷技能，暫停 Motor 與 Rigidbody2D 模擬，固定在受傷處播放；醉態操作與技能因相同的角色控制條件而被拒絕。播完才由原本的 LevelProgressController 回到最近檢查點，恢復操作並清除醉度與待處理的世界切換。

同時碰到其他障礙物不會重播或跳過動畫，也不能趁死亡進入出口。R 隨時可以取消動畫並重開；外部重生或停用元件也會取消舊流程，避免恢復後又被延遲重生。

跌出關卡使用獨立 `Fall` 反應：暫停物理 0.85 秒後才回到檢查點，讓失足原因有時間顯示。Day1／Day2 平常收起左側狀態說明，死亡時短暫顯示原因。第一關通風口與密道後階梯的連續踩踏預警分別為 1.5／1.1 秒，離開便取消預警。

死亡聲音透過共用 `death` FX cue 交給角色的 `CharacterAudioFx`：特殊受傷與跌落在反應開始時發出，一般障礙物由關卡管理器發出。所有遊玩地圖共用音效設定，立即重生會保留死亡尾音。按 R 回存點也沿用這個音效流程。詳見 [玩家音效 FX](Audio.md)。

目前已接上第一關七個碎玻璃區與 Day2 十一個電流區；Day3 的碎玻璃與光束也經由同一受傷入口觸發對應狀態。電流只有通電時觸發。醉漢、轉椅與掉落燈管維持 Generic 的既有障礙物反應。

D1／D2 的危險物件啟用 `LevelTrigger` 的 `Show Hazard Outline`，由共用呈現元件 `HazardOutline` 加上藍紫色碎玻璃描邊、金黃色電線描邊及深色外緣。描邊貼合原圖透明輪廓，跟隨移動、翻面及動畫；電線只在通電時顯示，斷電時收起。描邊不新增碰撞、不改變受傷或重生。D3 的危險元件與房間組合也會接入同一呈現；D1／D2 原接線、前後畫面及 Play 驗證位於 `verification/hazard-outline/`。

D1 另啟用 `Pulse Hazard Outline`：所有危險外框同步顯示 0.6 秒、完全隱藏 0.6 秒，反覆交替；原圖及碰撞持續存在。此選項預設關閉，D2 保留原本常駐描邊；驗證位於 `verification/d1-hazard-pulse/`。

D3 的碎玻璃／污染區、巡邏障礙物及升降鐵門使用相同的同步時鐘。升降鐵門只在危險板件啟用時顯示外框，世界狀態隱藏的障礙物不留下外框。房間組合只替 Hazard 類型接線，檢查點與出口不受影響。驗證與畫面位於 `verification/d3-hazard-blink/`。

新增障礙物時，在 `Stage One Zone > Hazard` 下選擇 Electricity 或 Broken Glass；Kind 維持 Hazard。使用共用 Runner 即可。其他關卡管理器也能呼叫 `response.TryReact(kind, respawnCallback)`，由自己的重生流程收尾。不要另外改寫技能或醉態鎖定。

**Over My Dead Body > Character > Install Hazard Reactions** 可重新建立動畫與既有場景接線。執行前儲存場景並停止 Play。Day2 與 Day3 建立工具也保留了對應障礙物類型，重建關卡後不會失去分類。

素材來源核對、原始備份、實際碰撞／八影格／技能中斷／檢查點／R 取消／停用清理測試與 Game View 圖片，見 `verification/character-hazards/`。
