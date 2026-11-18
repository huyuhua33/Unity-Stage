# 驗證入口與限制

以下路徑相對於專案根目錄。先讀實際 CLI schema；目前 Pipeline 使用 `enable`、`dry_run` 等參數名稱，部分通用指南中的 `enabled`、`dry-run` 不適用。

## 靜態檢查

```powershell
python <skill-dir>/scripts/check_architecture.py --project . --json
```

預設錯誤導致失敗；`--strict` 也將警告視為失敗。掃描使用有限的 C# 語法辨識，Unity 編譯才是條件編譯與套件相依性的最終判定。

`verification/project-organization/verify_structure.py` 僅比對 2026-11-16 這次整理的凍結快照。後續合法場景變更可能使它失敗，不應把歷史快照當作永遠不能修改的規則。

## 連線與編譯

```powershell
unity status --project-path <project> --format json
unity command --project-path <project> editor status --format json
unity command --project-path <project> editor set_auto_tick --enable true
unity command --project-path <project> script recompile
unity command --project-path <project> script recompile_status
```

確認非同步編譯回報 `completed` 且無錯誤才繼續。指定自己的專案；沙箱禁止本機 socket 時走正常權限流程，不用另一個專案代替目標。

## 依變更選取檢查

| 範圍 | 入口 | 條件 |
| --- | --- | --- |
| 技能、機制、醉態、FX 接線 | `OverMyDeadBody.Editor.CharacterAbilityVerification.Run()` | Edit Mode；原有 46 項檢查 |
| 主角 Prefab、Loadout、動畫資產、場景參照 | `VerifyPlayer.cs` → `VerifyPlayer.Audit` | Edit Mode；五個場景與八組動畫 |
| 實際移動、動畫、受傷、重置 | 同檔 → `VerifyPlayer.Runtime` | Play Mode；操作隔離角色及各場景角色 |
| 關卡進度、飛行、停用／重啟、重生與事件 | `VerifyLevelProgress.cs` → `VerifyLevelProgress.Run` | Play Mode；依次載入 Day1／Day2／Day3 |
| 第三關身體、機關、排程、房間 | `VerifyDay3.cs` → `VerifyDay3.Run` | Day3 Play Mode；會操作角色與房間 |
| 開場事件、出口、場景載入 | `VerifySceneLinks.cs` → `VerifySceneLinks.Run` | Play Mode；載入四個主場景 |

除首列外，上述檔案位於 `verification/project-organization/`。

```powershell
unity command --project-path <project> script eval 'return OverMyDeadBody.Editor.CharacterAbilityVerification.Run();'
unity command --project-path <project> script run --file verification/project-organization/VerifyPlayer.cs --entry VerifyPlayer.Audit
```

啟動自己負責的 Play 測試前，記錄現有場景、未儲存修改、Play 狀態與暫時設定。保留使用者已在進行的 Play 工作階段。專案提供 `OverMyDeadBody.Editor.StagePlayMode.Play(GameStage.Day1)` 等 Launcher 入口。先讓 Editor 背景更新，確認 `Application.runInBackground`，再透過 `job wait` 觀察 `Time.frameCount` 改變或讀驗證報告的起迄影格。

```powershell
unity command --project-path <project> script run --file verification/project-organization/VerifyLevelProgress.cs --entry VerifyLevelProgress.Run
```

同時查看回傳的 `success`、錯誤內容及報告內的 `passed`。`VerifyDay3.Run` 會將失敗寫入 JSON 後回傳，不能只看 CLI exit code。

完成自己啟動的測試後，停止 Play，恢復原編輯場景及暫時輸入／背景設定，再檢查：

```powershell
unity command --project-path <project> console status --format json
```

看 `groundTruth.compilationFailed` 與 `groundTruth.consoleErrors`；累積歷史計數不等於目前 Console。

## 已知限制

- `VerifySceneLinks` 使用開場公開事件與出口碰撞回呼，沒有證明桌面鍵盤焦點或 F1–F4。
- 背景合成鍵盤可能被 Input System 的 Game View 焦點規則過濾。本次 `scene-flow/play-verification.json` 保留失敗 probe，不得宣稱通過。
- 第三關驗證涵蓋機制與二十房間轉換，沒有證明完整連續無傳送通關。
- `OrganizeProject.cs`、`FinalizeOrganization.cs` 是有原始快照與前置條件的一次性遷移工具，日常驗證不要重跑。
