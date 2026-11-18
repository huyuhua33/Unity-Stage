# 關卡音樂與玩家音效 FX

Opening、IntroDemo、Day1、Day2、Day3、JumpPractice 與 SkillSandbox 均使用 `Assets/Prefabs/Presentation/Background Music.prefab`。音軌沿用現有 `Assets/Audio/Day1/BGM.mp3`，進場自動播放、循環、音量 0.22，使用 2D 音訊，不隨角色距離改變。每個場景只有一份有效背景音樂；切換場景時舊音源隨場景卸載，新場景從頭播放，關內重生不會重新建立音源。

調整全部關卡的音量或音軌時，編輯共用 Prefab 的 AudioSource。原有 Day2 `Street Music` 音源在場景中停用，避免兩份音樂疊加；`Day3Sfx` 保留酒瓶、機關與收集等第三關場景音效。玩家跳躍、放屁、技能與死亡改由下述共用音效 FX 播放。IntroDemo 的 Demo Camera 已補上 AudioListener。

**Over My Dead Body > Audio > Apply Music To All Levels** 可重新接入上述七個場景。此操作需要停止 Play 並先儲存目前場景；會保存修改前場景至 `verification/level-music/before/`。各關建立器也會接入共用音樂；不需要為了補音樂重建地圖。

接線工具為 `Assets/Scripts/Editor/Stages/LevelMusicInstaller.cs`，不增加全局管理者。保存場景的接線檢查、Play 模式的單一音源／非零音訊輸出／循環與重生驗證入口在 `verification/level-music/LevelMusicSetup.cs`，報告保存在同目錄。

## 共用玩家音效 FX

`CharacterAudioFx` 是每個角色自己的呈現元件，與視覺共用 `AbilityFxCues` 和 `Assets/Settings/CharacterAbilities/DefaultAbilityFx.asset`。聲音素材沿用既有 `Assets/Audio/Day3/Sfx`；素材所在目錄不限制播放地圖，不依賴場景中的 `Day3Sfx`。

| 玩家事件 | FX cue | 使用素材 |
| --- | --- | --- |
| 地面跳躍／二段跳 | `jump`／`jump.air` | `jump-1`、`jump-2` |
| 一階 J 放屁 | `fart.start` | `fart-1`～`fart-3` |
| 醉影舉起／丟出 | `throw.lift`／`throw.release` | `lift-1`／`throw-1` |
| 衝刺／升天 | `charge.start`／`ascend.start` | `knock-1`／`bigfart-1` |
| 技能破壞 | `impact` | `break-1`、`break-2` |
| B 留身體／收回 | `body.leave`／`body.recall` | `warp-1`／`recall-1` |
| 落地 | `land` | `land-1`、`land-2` |
| 觸電、碎玻璃、一般障礙物與跌落死亡 | `death` | `die-1` |

所有音效片段與每個 cue 的相對音量（dB）都在共用 FX Profile 的 `Sound Clips`／`Sound Gain Db` 中管理；統一輸出至 `Assets/Settings/CharacterAbilities/PlayerSfx.mixer` 的 Master 群組。`Assets/Prefabs/Abilities/FX_PlayerAudio.prefab` 保存 2D AudioSource 設定。每個角色只建立兩個可重用的聲道：一般動作與死亡；多個素材會避免連續選到相同片段，音效亂數不改變遊戲邏輯的亂數狀態。

五個遊玩地圖透過共用 `Runner.prefab` 繼承此元件。Opening 與 IntroDemo 則透過共用 `OMDB_InteractiveIntro.prefab` 接入同一套音效 FX；開場控制器只在實際起跳時發出 `jump`，不替未定義的放屁或死亡玩法製造事件。七個場景均有相同的音效 Profile 與音源 Prefab 入口。

死亡音效在受傷反應開始或跌落時播放一次，不會因重疊危險區重複播放，也不會在 R 重玩時額外播放。立即重生會清除舊動作聲，但保留死亡音效的尾音；停用音效元件或卸載角色會停止全部聲道。第三關不再另外訂閱跳躍／二段跳／落地，避免雙重播放；留身體傳送的視覺使用獨立 `body.teleport` cue，避免誤播技能破壞音。

**Over My Dead Body > Abilities > Install Shared Player Audio FX** 可重新接線兩份角色 Prefab；重複執行保留已指定的片段與音量。共用技能安裝工具與開場建立器也保留音效元件。

`verification/player-audio/VerifyPlayerAudio.cs` 提供 `Audit`（七場景與 cue 資料）及 `Runtime`（真實動作與 AudioSource 非零 PCM）驗證，結果寫入同目錄。Play 驗證涵蓋五張遊玩地圖的跳躍、二段跳、放屁、丟出／衝刺／升天、特殊與跌落死亡、死亡尾音、R 重玩、Mixer 路由、停用與重新訂閱；另驗證兩個開場／示範場景的實際跳躍音效。第三關 B 留身體／收回由 `verification/project-organization/VerifyDay3.cs` 補充驗證。

本次七場景接線與非零 PCM 播放檢查通過，第三關 70 項回歸亦通過；已停止測試並恢復 Day1 編輯場景與原音訊設定。全專案引用掃描另列出 TextMesh Pro 附帶 HDRP 範例場景／Volume Profile 的 3 個缺失腳本參照，未修改這些範例資產；目前 Unity 編譯及 Console 無錯誤。
