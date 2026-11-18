# 共用主角

所有遊玩場景統一使用 `Assets/Prefabs/Runner.prefab`，直接拖入關卡即可。角色根物件包含一套輸入、物理、移動、能力、醉態管理器與受傷反應；`Visual` 子物件包含一個 SpriteRenderer、Animator 與 RunnerAnimator。

Day1、Day2、Day3、JumpPractice、SkillSandbox 都連到同一個來源。原本的 Runner Day2 與 RunnerAbilities 版本已合併；各關的出生點、移動數值、技能清單和顯示層級保留於場景實例。新增關卡時，設定 `CharacterAbilityController > Initial Loadout`，不必複製另一份角色 Prefab。Day2Builder 與技能建立工具也沿用共用來源。

動畫使用 `Assets/Art/Characters/Protagonist` 的現有圖片，保留 512 × 512 畫布、100 PPU、中央 pivot 與參考 GIF 的逐格時間。

| 動畫 | 影格 | 觸發 |
|---|---:|---|
| Idle | 3 | 著地且停止 |
| Run | 8 | 著地移動；水平速度決定朝向 |
| Jump（Air 狀態） | 8 | 離地上升 |
| Fall | 8 | 離地下落 |
| Drink | 7 | 醉度增加 |
| Fart | 8 | 醉度降低 |
| Electrocute | 8 | 觸電 |
| GlassDeath | 8 | 踩碎玻璃死亡 |

喝酒與放屁只負責視覺呈現，不延後醉度、世界切換或改變移動規則。它們播完後回到當前移動狀態；受傷立即中斷這些動作。重生與狀態重設會清除尚未播放完的動作。開場演出的 UI 圖像與流程保留。

`verification/player-unification/before` 保留整合前的資產快照。`verify_files.py` 比對五個場景的有效參數、根物件元件與舊 Prefab 引用；`VerifyPlayer.cs` 提供 Unity 資產檢查及 Play Mode 驗證。執行後的 JSON 報告放在同一目錄。
