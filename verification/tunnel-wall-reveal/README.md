# Secret tunnel wall concealment

The Day1 scene overrode `Duct Cover (Closed) > SpriteRenderer.enabled` to false. The cover GameObject and contact trigger were active and their references were intact, but the disabled renderer exposed the tunnel before contact.

The repair removes only that scene override, inheriting the enabled wall renderer from the source prefab. The existing `StageSecretTunnel` then hides the passage before contact, reveals it when the player's collider reaches the entrance, conceals it on exit, and resets it on respawn. Runtime code, trigger dimensions, jump tuning and source prefabs were unchanged.

`inspection.json` records the pre-repair source and scene state. `before/Assets/Scenes/Day1.unity` preserves the scene before this repair, including earlier difficulty adjustments. `repair.json` records the repaired state. `play-verification.json` passed seven checks using the actual player collider and normal walking for entrance contact. Dialogue was suppressed only during the temporary test; stopping Play Mode restored normal dialogue state.

`concealed.png` and `revealed.png` show the same camera view before and after entrance contact. Unity was returned to Day1 in Edit Mode with no unsaved scene changes and no current console errors.

```powershell
unity command script run --file verification/tunnel-wall-reveal/RepairTunnelWall.cs --entry RepairTunnelWall.Apply
unity command script eval 'OverMyDeadBody.Editor.StagePlayMode.Play(OverMyDeadBody.GameStage.Day1);'
unity command script run --file verification/tunnel-wall-reveal/VerifyTunnelWall.cs --entry VerifyTunnelWall.Run
unity command editor.playmode stop
```
