# 放屁動畫加速

共用 `Assets/Animation/RunnerFart.anim` 的八格影像與順序保留，影格時間縮短為原本的 2/3：由 1.04 秒改成 0.693333 秒，播放速度為 1.5 倍。保留原 `.meta` GUID；Animator 狀態速度維持 1，`RunnerAnimator` 直接讀取新的 clip.length，因此動作結束與回到移動狀態會同步縮短。技能推力、操作規則與音效設定未修改。

`FartAnimationSpeed.Apply` 透過 Unity AnimationUtility 修改原生動畫資產，確認八格影像順序與長度。`Runtime` 在獨立測試場景實際以 K 消耗醉度放屁，確認全部 `fart_1`～`fart_8`、約 0.69 秒的動作時間、向上推進及返回移動動畫。精確結果見 `asset-verification.json`、`play-verification.json`。

可執行的角色重建工具 `verification/player-unification/UnifyPlayer.cs` 及兩個 `VerifyPlayer.Audit` 的動畫時長預期同步調整，避免重建時恢復舊速度。未重跑歷史整套角色操作測試、全關連續通關或 Player build。

驗證使用 Unity 6000.5.5f1。結束後停止自行啟動的 Play、回到原本 D1 編輯場景，並從本次作業前副本還原測試產生的 TMP 字型快取。背景自動更新原本已啟用並維持。`before/` 保存動畫、GUID 與字型副本。
