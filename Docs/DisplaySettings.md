# 畫面亮度

按 Esc 開啟選單，以 **BRIGHTNESS** 滑桿即時調整場景亮度。範圍為 50%–200%，中央的 100% 使用關卡原始亮度。可拖曳滑桿，或選取後使用左右方向鍵。選單文字不受亮度調整影響。

下方的 **ALERT BRIGHTNESS** 獨立調整障礙物警示框線，範圍同樣為 50%–200%，預設 100%。它只改變 `HazardOutline` 的描邊色彩亮度，保留原本色系、寬度、碰撞與同步閃爍節奏。暫停選單開啟時也會即時更新。

`Simple Game Menu.prefab` 上的 `GameBrightness` 保存玩家設定，以執行期間建立的 URP Volume 調整 `ColorAdjustments.postExposure`。滑桿使用 -1 到 +1 曝光值，換算為 0.5 到 2 倍亮度；100% 關閉額外 Volume 並還原相機設定。沒有 URP 相機資料元件的場景會在需要時自動加入。

設定以 PlayerPrefs 的 `OMDB.Display.Brightness` 保存，切換場景後沿用。關閉選單、停用元件、應用程式暫停或離開時寫入磁碟。Volume 與 Profile 僅存在於執行期間，不修改關卡或共用 Profile 資產。

警示框線使用獨立的 `OMDB.Display.AlertBrightness` 偏好值。`GameBrightness.AlertBrightness` 提供目前設定，`HazardOutline` 透過每個 Renderer 的 MaterialPropertyBlock 傳入 `_Brightness`，不修改共用材質。

驗證記錄與畫面位於 `verification/menu-brightness/` 與 `verification/menu-alert-brightness/`。
