# D3 同步危險外框

D3 沿用 D1 同步時鐘，顯示 0.6 秒、隱藏 0.6 秒。`Day3Danger` 接入碎玻璃／污染物與墜落物，`Day3Shutter` 接入危險板件，`Day3Room` 透過 `LevelTrigger.EnableHazardOutline` 接入巡邏者。原生房間或危險元件重建後仍會自動接線；沒有重建或儲存正式場景、房間 Prefab。

清醒／酒醉世界中未顯示的危險物件不會留下外框，升降鐵門只在危險板件啟用時顯示。僅建立呈現用 MeshRenderer，不新增碰撞或更動傷害、技能、角色、升降時序。檢查點與出口不建立危險外框。

Unity 6000.5.5f1 編譯及 Play 驗證通過：

- 20 個房間內有 74 個 Day3Danger、8 個巡邏 Hazard、12 個升降鐵門。
- 依序測試清醒 → 酒醉 → 清醒，所有實際啟用的危險元件均有閃爍外框。
- 清醒時 55 組、酒醉時 56 組持續存在的危險外框同步，分別觀察 4～5 次開關切換。
- 12 個升降鐵門在穩定啟用／收起狀態的外框與共用閃爍及碰撞狀態一致。
- 碰撞元件維持 1,064 個；檢查點與出口沒有被標示，測試期間無 Error／Exception／Assert。
- 架構掃描沒有錯誤，保留原有 5 項警告。沒有執行整關連續通關或 Player build。

`inventory.json`、`play-verification.json` 記錄實際場景與起迄影格；`D3-grade-*-on.png`／`off.png` 為 1280×720 Unity Camera 渲染，不含 Overlay UI。`before/` 保存本次作業前的 D3 場景及相關程式副本。

最後亦重跑 D1／D2 的既有驗證：D1 七組碎玻璃同步、D2 維持常駐外框。三個正式場景的檔案內容皆與本次作業前相同。驗證結束後停止自行啟動的 Play，回到原本 D1 編輯場景，並還原本次驗證產生的字型快取；auto-tick 維持原本已開啟的狀態。

退出 Play 時 Unity Editor 出現兩則引擎生命週期訊息：`Tried to enter EditModeScope while already in EditModeScope` 與 `Lifecycle ERROR ... EditMode ... already active`。Console 歷史在本次修改前也已有相同訊息；堆疊位於 UnityEditor／Unity.Scripting。Editor 已恢復 D1 Edit Mode、沒有未儲存場景修改或編譯錯誤；本次 Play 驗證期間未出現這些訊息。保留 Console 訊息，未清除或宣稱 Editor 完全沒有錯誤。
