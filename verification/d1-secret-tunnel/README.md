# D1 contact-based secret tunnel

The tunnel was bound to `WorldStageObject` at sober grade 0. Drinking opened it anywhere after three seconds; contact did not control visibility. The requested behavior is now provided by `StageSecretTunnel` on an always-active, separate BoxCollider2D trigger. The existing closed-cover artwork and blocker hide while the player touches the trigger and return after exit. Drunkenness is independent.

The saved prefab is `Assets/Prefabs/StageOne/Terrain/Duct Housing.prefab`. Its original cover, transform and sprite references remain intact. `Night Office.prefab` has the updated checkpoint instruction. The shared world installer preserves this contact-based setup when rerun. Original files are under `before/`.

Unity 6000.5.5f1 Play-mode verification passed 36 state/physics checks plus a real D-key walking approach from the service landing. The tests cover all four drunkenness levels, both entrances, departure, passing above/below, sobering inside, card-player escape, checkpoint respawn and R restart. See `verification.txt`.

Unity compiled successfully and reported zero current Console errors. `check_unity_project.py` checked 2,833 files with zero metadata/GUID/script-reference errors or warnings. The original Day2 edit scene was restored, saved and outside Play mode. D1's scene file was unchanged; it inherits the prefab fix. No temporary logging remains in project scripts.

To reapply, run Pipeline `script run --file verification/d1-secret-tunnel/ApplyD1Tunnel.cs --entry ApplyD1Tunnel.Apply` outside Play mode. To verify, use Stage Launcher to play D1, then run `VerifyD1Tunnel.Run` and `VerifyD1Tunnel.WalkFromCheckpoint` from `VerifyD1Tunnel.cs` through Pipeline `script run`.

References checked: Unity 6000.5 `MonoBehaviour.OnTriggerEnter2D`, `MonoBehaviour.OnTriggerExit2D`, and the installed Pipeline `Documentation~/commands/scripts.md` and `editor-lifecycle-and-observability.md`.
