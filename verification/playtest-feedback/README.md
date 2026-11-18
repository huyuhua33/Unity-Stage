# 試玩回饋驗證

本次修改包含開場最後一句與閉眼時序、Intro／Day1／Day2 對話框與字形置中、精簡教學說明、二段跳放屁呈現、密道周邊崩落預警、墜落延遲重生、可見道路變化後再播台詞、復原電線通電，以及兩位街道 NPC 的路面高度跟隨。

驗證結果：

- Unity 6000.5.5f1 編譯通過，最後 Console `compilationFailed=false`、`consoleErrors=0`。
- `CharacterAbilityVerification.Run()`：50 項共用技能檢查通過。
- `VerifyFeedback.Run()`：35 項實際關卡檢查通過，見 `play-verification.json`。
- `VerifyLevelProgress.Run()`：76 項關卡進度／飛行檢查通過，見 `../project-organization/level-progress-play.json`。
- `VerifyStoryDialogue.Audit()`：50 項劇情資產與接線檢查通過，見 `../story-dialogue/audit.json`。
- 架構掃描無錯誤；保留原有 TMP HDRP 範例的 3 個未解 GUID 警告，見 `architecture.json`。
- `git diff --check` 通過。

測試以實際場景的受控放置及輸入事件驗證，未涵蓋完整連續通關與桌面鍵盤焦點。測試結束已停止 Play Mode，恢復原本乾淨的 `Assets/Scenes/Day1.unity` 編輯場景；背景執行設定保留原值。

重跑流程：在乾淨 Edit Mode 呼叫 `VerifyFeedback.Prepare`，啟動 Play Mode 後呼叫 `VerifyFeedback.Run`，停止 Play Mode 後呼叫 `VerifyFeedback.Restore`。可用 `unity command --project-path . script run --file verification/playtest-feedback/VerifyFeedback.cs --entry <入口>` 執行。

`InspectFeedback.cs`／`inspection.json` 保存修改前的場景配置；`ProbeElectric.cs`／`electric-probe.json` 記錄道路復原前後的真實碰撞與受傷狀態。PNG 為測試期間相機與 Canvas 的畫面擷取；`day2-world-transition.png` 為地形已變化、對話框尚未顯示的交接畫面。
