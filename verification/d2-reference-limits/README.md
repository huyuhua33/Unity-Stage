# D2 格線參考限制補齊

2026-11-22，依使用者原附圖 `C:/Users/Siganmorfu/Downloads/image.png` 再次逐格比對固定牆體、地面與通道限制。參考圖為 5120 × 360；每格 20px 對應 Unity 0.625 單位。來源 SHA-256、灰色格線遮罩保存在 `reference.json`。

前次只將 13 個固定障礙改為完整碰撞；此次量測發現尚缺 8 段從畫面上方垂下的隔牆（共 150 個參考格），且第二個畫面的 West Cabinet 向右多出一格（7 個高度格）。機櫃圖像本身有透明右邊界，因此圖像和位置保留，只將碰撞寬度由 480px 修正為 440px。

修改內容：

- `Layout.json` 新增八段 `ceiling_walls`，記錄原圖對應的 X、頂部、底部與寬度；West Cabinet 新增 `collision_width: 440`。
- 八個 Street 房間 Prefab 的 Terrain 下新增 `Upper Boundary 01`～`08` 完整 BoxCollider2D，保留原圖下方開口。這些是格線圖的上方通行限制，沿用街景畫面，不新增美術。
- `Day2Builder` 同步建立隔牆並讀取專用碰撞寬度；素材準備工具也保留這些已編輯的資料。沒有重建 Day2 場景。
- 原有物件位置、圖像、酒、NPC、電線、推車、橋與世界變化配置保留；246 個原有 Transform 的位置／旋轉／縮放比較一致。場景沒有新增 overrides。

驗證：

- `grid-verification.json`：固定碰撞全圖 4,600 格中心取樣，比對後 **0 缺漏、0 多餘**。參考圖的輸送帶箭頭格與紫色條件路面視為支撐地面；依原先「其他物品維持現狀」範圍，現有可移位橋的八個單向支撐格獨立排除，不將其改為填滿格子的固定牆。格線比對使用清醒路面；新增的固定隔牆不隨醉度切換。
- `upper-boundaries-play.json`：40 項通過，檢查真實 D2 實例的世界座標與開口高度，並以 Runner 尺寸在隔離的 Unity 2D 物理場景驗證側面阻擋、撞底阻擋及下方通道可通行。
- `play-verification.json`：68 項原固定障礙回歸檢查通過，包括修正後機櫃的底部、側面、頂面支撐，以及原有四台推車和十瓶酒仍存在。
- Unity 建立器編譯完成，無編譯錯誤。未測整關連續通關。

修改前的場景、來源 Prefab、Layout、建立器與素材工具在 `before/`。驗證完成後停止 Play，恢復原本 Day1 編輯場景與 Opening 開始場景設定，auto-tick 維持原本狀態。

在已儲存的 D2 編輯場景重跑格線比對：

```powershell
unity command --project-path 'D:\Workspace\Unity Stage' script run --file verification/d2-reference-limits/InspectReferenceLimits.cs --entry InspectReferenceLimits.After
python -X utf8 verification/d2-reference-limits/compare_reference.py
```
