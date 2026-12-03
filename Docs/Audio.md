# 關卡音樂與玩家音效 FX

Opening、IntroDemo、Day1～Day5、JumpPractice 與 SkillSandbox 均使用 `Assets/Prefabs/Presentation/Background Music.prefab`，音量 0.22，2D 音訊。Prefab 上的 `LevelMusic` 在 Awake 停用原本的 AudioSource，改建四個同時循環的聲道，只調音量（等功率交叉淡化 1.2 秒）：

- 平常：配樂 B，`Assets/Audio/Music/bgm-b-sober.ogg`／醉版 `bgm-b-drunk.ogg`（33.91 秒循環，兩檔逐樣本對齊）。
- 劇情：配樂 A，`Assets/Audio/Day3/Music/bgm-sober.mp3`／醉版 `bgm-drunk.mp3`。任一 `NarrativePlayer.IsPlaying`，或 `IntroStage` 在 Intro 階段時切到 A；A 每次從頭播，B 不中斷。場景開頭 0.3 秒內直接定位、不淡入。
- 醉版：場景角色 `WorldGrade > 0`。
- 跨場景：第一個 `LevelMusic` 移到 DontDestroyOnLoad，之後場景裡的同一 Prefab 在 Awake 自行刪除，音樂不中斷；`sceneLoaded` 時重新尋找角色與 `NarrativePlayer`。
- 對拍：B 92.004 BPM、首拍 0.221 秒；A 99.986 BPM、首拍 0.398 秒（由 onset 分析得出，循環長度正好是整數拍）。B→A 在 B 的下一拍用 `PlayScheduled` 從 A 的首拍開始；A→B 把靜音中的 B 移到使其拍點對上 A 的下一拍，再開始淡化。
- 暫停：`SimpleGameMenu.AnyOpen` 時音量 ×0.55、每層 `AudioLowPassFilter` 降到 900 Hz（0.25 秒）。
- 壓低：`LevelMusic.Duck(level, seconds)`；死亡 0.35／0.9 秒、過關 0.2／1.6 秒，0.08 秒壓下、0.6 秒回來。

B 的循環由 Gemini 試聽檔 `配樂候選B-電子偷溜.mp3` 以 DrunkenRoomStudio `loop.py` 的方法切出（從 2 秒起、13 小節 @92 BPM），醉版為 `vibrato=f=0.5013:d=0.06,aecho=0.8:0.7:60:0.25`；兩者都先接成三圈處理再取中間一圈，接縫不跳音。每個場景只有一份有效背景音樂；切換場景時舊音源隨場景卸載，新場景從頭播放，關內重生不會重新建立音源。

調整全部關卡的音量或音軌時，編輯共用 Prefab 的 AudioSource。原有 Day2 `Street Music` 音源在場景中停用，避免兩份音樂疊加；`Day3Sfx` 保留酒瓶、機關與收集等第三關場景音效。玩家跳躍、放屁、技能與死亡改由下述共用音效 FX 播放。IntroDemo 的 Demo Camera 已補上 AudioListener。

**Over My Dead Body > Audio > Apply Music To All Levels** 可重新接入上述場景，並更新 Prefab 的四首配樂（只更新 Prefab：**Audio > Update Music Prefab**）。此操作需要停止 Play 並先儲存目前場景；會保存修改前場景至 `verification/level-music/before/`。各關建立器也會接入共用音樂；不需要為了補音樂重建地圖。

接線工具為 `Assets/Scripts/Editor/Stages/LevelMusicInstaller.cs`，不增加全局管理者。保存場景的接線檢查、Play 模式的單一音源／非零音訊輸出／循環與重生驗證入口在 `verification/level-music/LevelMusicSetup.cs`，報告保存在同目錄。

## 共用玩家音效 FX

`CharacterAudioFx` 是每個角色自己的呈現元件，與視覺共用 `AbilityFxCues` 和 `Assets/Settings/CharacterAbilities/DefaultAbilityFx.asset`。聲音素材沿用既有 `Assets/Audio/Day3/Sfx`；素材所在目錄不限制播放地圖，不依賴場景中的 `Day3Sfx`。

| 玩家事件 | FX cue | 使用素材 |
| --- | --- | --- |
| 地面跳躍 | `jump` | `jump-1`、`jump-2` |
| 二段跳／一階 J 放屁 | `fart.start` | `fart-1`～`fart-3` |
| 醉影舉起／丟出 | `throw.lift`／`throw.release` | `lift-1`／`throw-1` |
| 衝刺／升天 | `charge.start`／`ascend.start` | `knock-1`／`bigfart-1` |
| 技能破壞 | `impact` | `break-1`、`break-2` |
| B 留身體／收回 | `body.leave`／`body.recall` | `warp-1`／`recall-1` |
| 落地 | `land` | `land-1`、`land-2` |
| 觸電、碎玻璃、一般障礙物與跌落死亡 | `death` | `die-1` |

所有音效片段與每個 cue 的相對音量（dB）都在共用 FX Profile 的 `Sound Clips`／`Sound Gain Db` 中管理；統一輸出至 `Assets/Settings/CharacterAbilities/PlayerSfx.mixer` 的 Master 群組。`Assets/Prefabs/Abilities/FX_PlayerAudio.prefab` 保存 2D AudioSource 設定。每個角色只建立兩個可重用的聲道：一般動作與死亡；多個素材會避免連續選到相同片段，音效亂數不改變遊戲邏輯的亂數狀態。

五個遊玩地圖透過共用 `Runner.prefab` 繼承此元件。Opening 與 IntroDemo 則透過共用 `OMDB_InteractiveIntro.prefab` 接入同一套音效 FX；開場控制器只在實際起跳時發出 `jump`，不替未定義的放屁或死亡玩法製造事件。七個場景均有相同的音效 Profile 與音源 Prefab 入口。

死亡音效在受傷反應開始或跌落時播放一次，按 R 回存點會清除舊動作聲並保留已播放的死亡尾音。停用音效元件或卸載角色會停止全部聲道。第三關不再另外訂閱跳躍／二段跳／落地，避免雙重播放；留身體傳送的視覺使用獨立 `body.teleport` cue，避免誤播技能破壞音。

**Over My Dead Body > Abilities > Install Shared Player Audio FX** 可重新接線兩份角色 Prefab；重複執行保留已指定的片段與音量。共用技能安裝工具與開場建立器也保留音效元件。

`verification/player-audio/VerifyPlayerAudio.cs` 提供 `Audit`（七場景與 cue 資料）及 `Runtime`（真實動作與 AudioSource 非零 PCM）驗證，結果寫入同目錄。Play 驗證涵蓋五張遊玩地圖的跳躍、二段跳、放屁、丟出／衝刺／升天、特殊與跌落死亡、死亡尾音、R 重玩、Mixer 路由、停用與重新訂閱；另驗證兩個開場／示範場景的實際跳躍音效。第三關 B 留身體／收回由 `verification/project-organization/VerifyDay3.cs` 補充驗證。

本次七場景接線與非零 PCM 播放檢查通過，第三關 70 項回歸亦通過；已停止測試並恢復 Day1 編輯場景與原音訊設定。全專案引用掃描另列出 TextMesh Pro 附帶 HDRP 範例場景／Volume Profile 的 3 個缺失腳本參照，未修改這些範例資產；目前 Unity 編譯及 Console 無錯誤。

## 全域音效 GameSfx

`GameSfx.Play(cue)` 播放不屬於單一角色的聲音，任何場景都能用：音效庫 `Assets/Resources/Audio/GameSfxLibrary.asset`，播放器在第一次使用時建立（8 個 2D 聲道，輸出到 `PlayerSfx.mixer` 的 Master）。每個 cue 有音量、隨機音高、最短間隔，以及 `yieldTo`（指定的 cue 在 0.35 秒內響過就不出聲）。

**Over My Dead Body > Audio > Build Game Sfx Library** 由 `Assets/Audio/Sfx` 與 `Assets/Audio/Day3/Sfx` 依檔名 `<名稱>-<n>` 重建音效庫；cue 設定表在 `Assets/Scripts/Editor/Stages/GameSfxInstaller.cs`。

| cue | 觸發 | 素材 |
| --- | --- | --- |
| `ui.open`／`ui.close`／`ui.confirm`／`ui.back` | `SimpleGameMenu` 開關、進按鍵設定、切換無限跳、返回 | `ui-*` |
| `ui.move` | 任一 uGUI 選取物改變（GameSfx 監看 EventSystem） | `ui-move-1` |
| `talk`／`talk.next` | `DialogueView` 每顯示 2 個字（標點、空白不響）／翻頁或下一句 | `talk-1～3`／`talk-next-1` |
| `room` | 首次進入房間 | `room-1` |
| `checkpoint` | `LevelProgressController` 換重生點（不含第一個、開場 0.5 秒內） | `checkpoint-1` |
| `death.zap`／`death.glass`／`death.fall` | `ReceiveHazard` 依種類，疊在角色原本的 `die-1` 上 | `zap-*`／`shatter-*`／`fall-1` |
| `train.warn`／`train.pass`／`launch` | 第五天：列車警示開始／列車進站／被身體拋射。打破板子用 `break`，踢飛垃圾桶怪用 `bounce` | `train-warn-1`／`train-pass-1`／`launch-1`（2026-12-03 用 ffmpeg 合成的原創音，無授權問題） |
| `respawn`／`clear` | 重生／過關 | `respawn-1`／`clear-1` |
| `step` | `RunnerSquash`：有啟用 `PlatformerInput` 的角色在地上、水平速度 > 1.5 | `step-1～5` |
| `world.drunk`／`world.sober` | 角色 `WorldStageChanged` | `stageUp-1`／`stageDown-1` |
| `drink`、`bounce`、`crumble` 等 | `Day3Sfx.Play` 在場景沒有 `Day3Sfx` 時改走 GameSfx | `Assets/Audio/Day3/Sfx` |

新素材 `Assets/Audio/Sfx/*.ogg` 取自 Kenney Interface Sounds、Impact Sounds、Digital Audio、Music Jingles（CC0），以 DrunkenRoomStudio `make-sfx.sh` 同一串處理（降到 16 kHz 再升回、9 bit log 壓縮混 30%、去頭尾靜音、loudnorm）。`GameFeel` 和 `GameSfx` 的 DontSave 物件會在 `Application.quitting`（編輯器離開 Play）時刪除，避免留在編輯模式改到相機。
