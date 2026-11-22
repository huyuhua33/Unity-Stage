# D1 障礙物框線閃爍

在 D1 的 11 個 Hazard 啟用 `LevelTrigger.pulseHazardOutline`。依使用者指定的「有框線 → 沒框線」行為，整圈描邊顯示 0.6 秒、完全隱藏 0.6 秒，反覆交替。每個物件的初始相位稍微錯開。只有獨立的描邊物件開關，障礙物原圖與傷害碰撞持續存在；D2 未啟用。

Unity 6000.5.5f1 編譯及實際 Play 驗證通過：

- D1 11 個描邊的閃爍選項開啟；實際取樣完整顯示與完全隱藏兩種狀態，重複切換至少兩次。原圖持續可見、tint 未改變、傷害碰撞維持啟用。取樣結果見 `play-verification.json`。
- 描邊停用／重啟正常；D1 碰撞數仍為 64。
- D2 13 個描邊的閃爍選項關閉，取樣描邊持續顯示；碰撞數仍為 84。D2 場景與本次作業前的位元組內容一致。
- Shader 支援目前平台，沒有 Shader 編譯錯誤；驗證期間未觀察到 Error／Exception／Assert。

`play-verification.json` 保存實際取樣與起迄影格；`D1-frame-on.png`／`D1-frame-off.png` 是 1280×720 的 Unity Camera 渲染。較早的 `D1-bright.png`／`D1-dim.png` 保留前一版明暗效果。沒有執行整關連續通關或 Player build。

已停止自行啟動的 Play，回到原本的 D1 編輯場景，沒有未儲存場景修改。Auto-tick 原本開啟並維持；驗證產生的 TMP 動態字型快取已由本次作業前的副本還原，保留原有使用者內容。`before/` 保存此次修改前的場景、程式、Shader 及字型副本。
