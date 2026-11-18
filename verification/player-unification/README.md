# Shared player verification

The shared source is `Assets/Prefabs/Runner.prefab`. Eight animation families use the existing protagonist frames and their original GIF timings. The two former player variants have been migrated and retired; their original files and all touched pre-migration assets are retained under `before/`.

Verified in Unity 6000.5.5f1:

- `VerifyPlayer.Audit`: all eight clip families have the correct frame sources, frame counts, durations and transitions; all five gameplay scenes inherit one Runner with valid internal references, their original loadouts and no missing scripts.
- `VerifyPlayer.Runtime`: actual grounded idle, running, facing, jump ascent, falling and landing; advancing drink/sober sprites; hazard priority and control locking; interrupted action cleanup, recovery and respawn; one-shot completion; grade limits, drinking and reset in all five gameplay scenes. The report records advancing frame counts.
- Existing `CharacterAbilityVerification.Run`: all 46 architecture checks pass, including world delay, movement ownership, skill grants/revocation, shared-asset isolation, status manager and FX wiring.
- `python verification/player-unification/verify_files.py`: effective scene settings match the original snapshot; all ten root gameplay/physics component records are unchanged; there are no retired-prefab references; every scene except the migrated Day2 is byte-for-byte unchanged, including Opening.

Reports: `animation-audit.json`, `audit.json`, `play-verification.json`, `file-verification.json`.

The C# helpers run through Unity Pipeline's `script run --file ... --entry ...`. Run the audit in Edit mode for scene checks; while playing it intentionally performs only the read-only asset checks. The runtime check temporarily creates an isolated physics fixture and loads gameplay scenes. `UnifyPlayer.Install` is the migration builder; it requires saved scenes and Edit mode.
