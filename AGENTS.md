# 給 AI 的說明

動手之前先讀 `Docs/企劃/`（從 `Docs/企劃/README.md` 開始），再讀跟手上工作有關的那一天。

- 標【已定】的照做。標【待決定】的先問使用者，不要自己選。
- 改了規則、數值、關卡或機關，同一次工作裡把對應的企劃書一起更新。
- 企劃書用繁體中文、條列、短句，讓不寫程式的人看得懂。
- 設計或改關卡之前，逐條對照 `Docs/企劃/關卡世界.md` 第九節「設計原則」，特別是「難度曲線」：一天分四段，難度一路往上；舊機關放前兩段，新機關放後兩段。
- 其他專案說明在 `CLAUDE.md`。

# Over My Dead Body 專案記憶

- 使用 `$omdb-level-characters` 查閱、核對或更新角色設定文件。技能來源在 [SKILL.md](Tools/Skills/omdb-level-characters/SKILL.md)。

- 查詢或調整各關角色數值、技能、出生點、重生、NPC 或酒瓶配置時，先讀 [各關角色數值與設定](Docs/LevelCharacters.md)。
- 以工作區的 `.unity` 場景實例覆寫、`.prefab` 及 Loadout 資產核對有效設定。序列化省略的欄位再查 C# 初始值，並用執行程式確認輸入與重置規則。
- 主角預設單跳，二段跳由 K 消耗酒量放屁提供。空中成功撿酒即可再按 K。普通空中跳只從暫停選單的 `Unlimited Jumps` 作弊開關啟用，關卡距離以關閉作弊時的跳躍與酒瓶路線核對。 [跳躍與放屁規則](Docs/LevelCharacters.md#二段跳與空中放屁)
- 正式流程為 Opening → Day1 → Day2 → Day3 → Day4 結算。玩家可回標題，或從工廠 3-20 出口沿地圖前往選玩的 Day5（4-1～4-20），完成後回標題。五關共用 Runner 的基礎跑跳。Day2 一次只持有 1 瓶，D1／D2 的角色醉度立即更新，世界在最後一次變更後跟進。Day3（3-0～3-10）與 Day4（3-11～3-20）共用 `Day3Loadout`，一次只持有 1 瓶，以 J 留身體／收回，清醒與微醺逐筆排程。 [角色設定表](Docs/LevelCharacters.md) · [展場排行榜](Docs/Leaderboard.md)
- 改動角色或關卡配置時，同步更新角色設定表的受影響項目與查核日期。共用元件與關卡職責查 [專案架構](Docs/Architecture.md)。
- 鍵盤 F7 開關簡單模式，每天通關時關閉。Day2～Day5 每個遊玩房間多一瓶酒（3-16 起點太窄除外，補給不放在站位或重生點），持酒上限加一瓶，未啟用的可變地板持續顯示淡色上緣。技能耗酒和地板碰撞照原本規則。 [簡單模式](Docs/企劃/README.md#展場每人二十分鐘)
- 共用暫停選單的 `Controls` 可自訂鍵盤主鍵與備用鍵，沿用既有鍵帽圖像。預設值由 `InputSystem_Actions.inputactions` 定義，`KeyboardBindings` 管理鍵盤衝突與 PlayerPrefs 覆寫。`ControlPrompts` 依目前使用的裝置切換提示，`Controls` 也可查看手把配置。測試加酒、選關、切房、自動遊玩、過關幻影、除錯飛行及無限跳躍由鍵鼠操作。更改操作時以 Input Action 名稱接線，並同步查核 Day1 跳躍提示、Day2 首瓶教學與開場提示。Esc 用於取消改鍵，F1–F5 保留給開發跳關。 [按鍵提示](Docs/KeyHints.md) · [預設操作](Docs/LevelCharacters.md#共用-runner-數值)
