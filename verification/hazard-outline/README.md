# D1／D2 危險物件描邊

僅在 `Assets/Scenes/Day1.unity` 的 11 個及 `Day2.unity` 的 13 個 Hazard 啟用 `showHazardOutline`。其他關卡未啟用。D1 原有使用者場景修改保留；安裝前場景副本在 `before/Assets/Scenes/`。

`HazardOutline` 只讀取既有 SpriteRenderer、動畫影格、翻面、Transform 及 Collider2D 狀態。Shader 在透明輪廓外繪製約 4 個素材像素寬的色框及深色外緣：碎玻璃為藍紫色，電線為金黃色；不替換原圖、不新增碰撞。電線外框只在通電時顯示。材質放在 Resources，讓 Player build 保留 Shader 參照。

驗證已在 Unity 6000.5.5f1 執行：

- Unity 編譯完成；Shader 支援目前平台，無 Shader 錯誤。
- D1：11 個危險物件取得外框；停用／重啟呈現、隨物件移動正常。
- D2：13 個危險物件取得外框；實際觀察通電及斷電週期，外框與通電狀態一致；三秒世界切換及角色重置正常。
- 檢查點與出口未建立危險外框。D1／D2 碰撞數維持 64／84。
- Play 驗證記錄起迄影格 478／3108，未觀察到 Error／Exception／Assert。
- 架構檢查無錯誤；保留原有 5 項警告（Autopilot 對第三關型別的相依，以及 TMP 範例缺少的 HDRP 參照）。

`Day1-before.png`／`Day1-after.png` 及 `Day2-unpowered.png`／`Day2-powered.png` 是 1280×720 的 Unity Camera 渲染，不含 Overlay UI。未執行完整連續通關或 Player build。

驗證後已停止 Play 並回到 D1，無未儲存場景變更；背景自動更新原本已開啟並維持。TMP 動態字型資產原本即有修改，Play 過程另產生字形快取更新，未以 Git 版本覆蓋使用者內容。

重跑：停止 Play 後執行 `VerifyHazardOutline.Install`；透過 `StagePlayMode.Play(GameStage.Day1)` 啟動後執行 `VerifyHazardOutline.Run`。兩個入口均使用 `unity command --project-path "D:/Workspace/Unity Stage" script run --file verification/hazard-outline/VerifyHazardOutline.cs --entry <入口>`。
