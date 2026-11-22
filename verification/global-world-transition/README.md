# 全關卡世界切換

2026-11-22。承接 `verification/immediate-bottle-pickup/`，將「拾酒立即更新角色，世界只延遲視覺與地圖」套用到全部遊玩場景。

- D1、D2、JumpPractice、SkillSandbox 使用既有共用 `DelayedWorld.asset`，延遲 0.8 秒。
- D3 的 `BottleLoop.asset` 和 `Day3LoopMechanicDefinition` 新建預設值也改為 0.8 秒；保留逐筆世界變化佇列、留身體及返回不清空倒數的原有行為。
- 全部場景沿用共用 0.15 秒的視覺脈衝淡出。
- D3 動態 HUD、D2 來源 HUD／檢查點提示、D2 建立器均移除過時的三秒提示；沒有重建場景或變更物件位置。
- 角色醉度上限、受傷／技能規則、酒瓶重生與地形防夾保留。地形與角色重疊時仍延後出現，安全延後不阻擋拾酒。

`audit.json` 確認五張真實場景的 Loadout／世界機制均為 0.8 秒，且已無三秒 UI 提示。

`play-verification.json` 的 40 項檢查通過：依次載入五張真實場景，檢查世界變化前角色立即增加醉度、一秒內完成世界狀態提交、視覺脈衝淡出及重置。D3 使用真實酒瓶 trigger，測試拾取 → 留身體返回 → 立即拾取另一瓶 → 收回，並確認世界照原佇列順序提交 1 → 0 → 1。其他四張場景實測提交時間約 0.80 秒，D3 的連續事件在首次接觸後約 0.87 秒全部提交。

第一次驗證腳本使用發行場景載入 API，無法載入未加入 Build Profiles 的 SkillSandbox；已修正為 Editor 的場景載入 API 並完整重跑通過。此為驗證工具問題，沒有修改 Build Profiles。

驗證使用程式動作與角色重新定位；不代表各關整段無傳送通關或桌面實體鍵盤焦點測試。停止 Play 後恢復原本 Day1 編輯場景，正常 Play 的 Opening 起始設定與原 auto-tick 狀態保留。

```powershell
unity command --project-path 'D:\Workspace\Unity Stage' script run --file verification/global-world-transition/AuditGlobalWorld.cs --entry AuditGlobalWorld.Run
# 在 Stage Launcher 啟動任一遊玩場景後執行：
unity command --project-path 'D:\Workspace\Unity Stage' script run --file verification/global-world-transition/VerifyGlobalWorld.cs --entry VerifyGlobalWorld.Run --timeout 90
```
