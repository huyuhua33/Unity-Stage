# 共用主角

所有遊玩場景統一使用 `Assets/Prefabs/Runner.prefab`，直接拖入關卡即可。角色根物件包含一套輸入、物理、移動、能力、醉態管理器與受傷反應；`Visual` 子物件包含一個 SpriteRenderer、Animator 與 RunnerAnimator。

根物件的 `CharacterAudioFx` 與視覺共用 FX cue／Profile，管理跳躍、放屁、技能及死亡音效，五個遊玩地圖直接繼承。開場與示範走廊的 UI 角色也接上同一音效 FX。片段、音量、Mixer 與聲道生命週期見 [音樂與玩家音效](Audio.md)。

Day1、Day2、Day3、JumpPractice、SkillSandbox 都連到同一個來源。原本的 Runner Day2 與 RunnerAbilities 版本已合併；各關的出生點、移動數值、技能清單和顯示層級保留於場景實例。新增關卡時，設定 `CharacterAbilityController > Initial Loadout`，不必複製另一份角色 Prefab。Day2Builder 與技能建立工具也沿用共用來源。

動畫使用 `Assets/Art/Characters/Protagonist` 的現有圖片，保留 512 × 512 畫布、100 PPU、中央 pivot 與參考 GIF 的逐格時間。

| 動畫 | 影格 | 觸發 |
|---|---:|---|
| Idle | 3 | 著地且停止 |
| Run | 8 | 著地移動；水平速度決定朝向 |
| Jump（Air 狀態） | 8 | 離地上升 |
| Fall | 8 | 離地下落 |
| Drink | 7 | 醉度增加 |
| Fart | 8 | 二段跳，或一階醉度按 J 施展放屁技能 |
| Electrocute | 8 | 觸電 |
| GlassDeath | 8 | 踩碎玻璃死亡 |

E／K 是可控制的醉度元素：E 增加、K 降低醉度；降低醉度不施展技能、不播放放屁動畫，也不產生推力。所有地圖的 J 共用同一技能階序：一階放屁向上推進、二階衝→丟、三階升天→衝→丟，不消耗醉度。第三關留身體／收回改用獨立 B 操作。動畫播完後回到當前移動狀態；受傷立即中斷動作。重生與狀態重設會清除尚未播放完的動作。開場演出的 UI 圖像與流程保留。

`verification/player-unification/before` 保留整合前的資產快照。`verify_files.py` 比對五個場景的有效參數、根物件元件與舊 Prefab 引用；`VerifyPlayer.cs` 提供 Unity 資產檢查及 Play Mode 驗證。執行後的 JSON 報告放在同一目錄。
