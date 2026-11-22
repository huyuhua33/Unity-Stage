# 酒瓶立即拾取與快速世界切換

2026-11-22。D2 連續碰到酒瓶時，原本共用醉階機制會因世界仍在等待切換而拒絕增加醉度，導致第二瓶留在場景中。`baseline.json` 以真實 D2 拾取碰撞重現此問題。

修正共用 `DrunkGradeMechanicDefinition`，讓酒瓶／E 與 K 立即改變角色醉度；等待世界變化或地形防夾不再阻擋拾取。醉度上限、受傷與技能鎖定沿用原規則；滿額時保留酒瓶。酒瓶本身的重生規則、位置及 Prefab 沒有改動。

共用 `DelayedWorld.asset` 與新資產的預設值由 3 秒改成 0.8 秒，世界跟隨最後一次角色醉度更新；`WorldStateFeedback` 的切換脈衝由原本較長的呈現縮為 0.15 秒。世界變更只控制視覺與地圖，不等待角色收集、醉度更新或 K 消耗。D3 的專屬身體返回及逐筆佇列機制不在本次修改範圍。

驗證結果：

- Unity 編譯完成，無編譯錯誤。
- `play-verification.json`：17 項通過，使用 D2 原有十瓶酒與真實 trigger 接觸，包含延遲期間的連續拾取、滿額不重設倒數、實際世界在一秒內更新、醉態道路啟用、快速視覺淡出、K 後立即補酒、地形等待期間拾取與重置。
- `verification/skill-availability/play-verification.json`：RunnerLoadout 與 Day2Loadout 都通過空中連續 K、動畫重新播放、世界追蹤最新醉度、地形防夾、受傷限制及重置回歸。該驗證已改為讀取實際世界延遲設定。
- 共用的 `CharacterAbilityVerification` 已更新為立即增醉與設定的延遲時間，但完整檢查會在既有的 D3「K 應保留速度、不放屁」斷言失敗；本次未修改 D3 執行期規則。D2 的專項驗證均通過。
- 以程式控制角色重新定位來產生實際碰撞；沒有測試桌面鍵盤焦點或整關連續通關。

修改前的程式、設定及文件保留在 `before/`。測試結束停止 Play，恢復原本 Day1 編輯場景與 Opening 開始場景設定；auto-tick 維持原本啟用。

重跑 D2 專項測試：在 Stage Launcher 啟動 D2 後執行：

```powershell
unity command --project-path 'D:\Workspace\Unity Stage' script run --file verification/immediate-bottle-pickup/VerifyImmediateBottles.cs --entry VerifyImmediateBottles.Run
unity command --project-path 'D:\Workspace\Unity Stage' script run --file verification/skill-availability/VerifyFartAvailability.cs --entry VerifyFartAvailability.Run
```
