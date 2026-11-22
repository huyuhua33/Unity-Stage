# D2 固定牆體／障礙碰撞

2026-11-22，依使用者提供的八房間格線圖，將 D2 的 13 個固定高台、機櫃、支架、窄柱改為完整實體障礙。此前它們都是 0.14 單位高的單向頂面，角色能在底下通行。

`Layout.json` 已有這些實體的完整 `width`、`base`、`top`，本次沿用其既有擺放與完整尺寸。更新 `Assets/Prefabs/Day2/Props/` 的 13 個來源 Prefab，並同步 `Day2Builder.BuildProp`，不重建場景。保留既有單向 Effector 元件的序列化 ID，但停用且取消碰撞器對它的使用；後續新建的固定障礙不再新增 Effector。

修改前的 Day2 場景及 13 個 Prefab 在 `before/`。`changes.json` 記錄碰撞前後尺寸，以及 493 個未變更的場景元件；場景無新增修改。`serialized-verification.json` 比對 13 個 Prefab，確認只有碰撞大小、偏移、Effector 使用與啟用狀態變更，位置、圖像、引用與其他設定完全相同。推車和橋樑維持原有單向平台。

驗證：

- Unity 編譯完成，無編譯錯誤。
- `VerifyD2Walls.Run`：68 項通過；檢查真實 D2 實例，並以 Runner 碰撞形狀與來源 Prefab 在隔離的 Unity 2D 物理場景測試 13 個障礙的低處左右側、向上撞底與落地支撐。
- `VerifyD2Tutorial.Run`：沿用首次喝酒驗證程式，22 項通過；包含真實拾酒、K 輸入、飛行、落到 Training Left、恢復控制、取消與重生清理。結果及截圖放在 `tutorial/`，不覆寫原教學驗證資料。
- 未驗證實體桌面鍵盤焦點或整關連續通關。

在已儲存的 D2 Edit 場景執行修正：

```powershell
unity command --project-path 'D:\Workspace\Unity Stage' script run --file verification/d2-solid-walls/RepairD2Walls.cs --entry RepairD2Walls.Apply
```

用 Stage Launcher 啟動 D2 後可執行兩個驗證入口。完成本次驗證後已停止 Play，恢復原先 Day1 編輯場景；auto-tick 維持原本啟用狀態。
