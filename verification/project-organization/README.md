# Project organization — 2026-11-16

Project: Unity Stage / Over My Dead Body, Unity 6000.5.5f1.

## Changes

- Moved 89 first-party scripts through Unity AssetDatabase into responsibility folders, preserving all original script GUIDs.
- Renamed StageOneProgress to LevelProgressController, StageOneZone to LevelTrigger, and Day3Shuttle to ShuttlePlatform2D. Added MovedFrom; preserved namespaces, assembly names, serialized field names and event method names.
- Extracted flight movement, safe exit and temporary physical control into the per-character CharacterDebugFlight object. LevelProgressController retains existing serialized configuration, gameplay permissions and objective presentation.
- Grouped all first-party Editor tools under Assets/Scripts/Editor. Current builders and active C# verification helpers use the new shared types; historical before snapshots retain their original names.
- Updated Day2's four persistent respawn listener type names through SerializedObject. All other 179 captured serialized assets remain byte-for-byte identical. Day2's only text changes are those four type names.
- Added Docs/Architecture.md in Traditional Chinese; updated current guides and README links.
- Created Tools/Skills/omdb-architecture and installed the identical four-file package in the user's Codex skills directory. The package includes a read-only checker with no third-party runtime dependencies.

## Validation completed

| Check | Result / evidence |
| --- | --- |
| Unity compilation | completed, failed=false |
| Existing ability architecture | 46 checks passed before and after in CLI output; recorded in summary.json |
| Player assets and five-scene references | audit.json, animation-audit.json; passed |
| Actual shared player movement, animations, injury, grade and reset | play-verification.json; passed with advancing frames |
| Three-stage level progression / flight / injury / persistent listeners | level-progress-play.json; 76 checks passed |
| Day3 mechanisms and 20-room transitions | day3/play-verification.json; 66 PASS entries and 2 trace entries |
| Title event, real exit callbacks, scene transitions, completion, Launcher | scene-links.json; 8 checks passed |
| Frozen migration identity/content comparison | verify_structure.py; 89 script GUIDs preserved, 180 serialized assets checked |
| General Unity metadata/script reference scan | 2,860 files, 0 errors, 0 warnings |
| New skill's strict architecture scan | architecture-check.json; 90 scripts, 1,535 metadata files, 168 supported serialized assets, 0 errors/warnings |
| Safeguard failure scenarios | test_architecture_skill.py; 10 isolated tests passed |
| Skill Creator validation | Skill is valid; source and installed copies verified identical |
| Whitespace and documentation links | relevant tracked text diff check and new-file checks passed; current document links resolve |

The general checker and the new architecture checker count different file categories. Neither substitutes for compilation or gameplay checks.

## Limits and operational state

The synthetic-keyboard four-stage probe timed out waiting for Day1 while the Editor was unfocused. Its report remains in scene-flow/play-verification.json. VerifySceneLinks subsequently passed through the title's public gameplay event and the actual exit collision callbacks; it does not claim keyboard-focus or F1–F4 coverage.

The Day3 checks do not establish a continuous no-teleport solution through all twenty rooms. No player build or performance profiling was performed.

The Editor was returned to stopped Play mode with the original Day2 scene open and clean. Start-from-intro remains enabled; pre-existing auto-tick remains enabled at 16 ms. Ground-truth Console errors and warnings were zero, and compilationFailed was false. Historical log counts were retained.

The first move attempts encountered AssetDatabase folder/registry timing. Direct metadata comparison and an all-asset preflight established that no GUID changed; movement then completed successfully. preflight.json records the evidence. No scene rebuilders were run. Existing user modifications and untracked assets were retained; nothing was committed.

Skill Creator's validation dependency PyYAML was placed only in the ignored Temp/skill-validation-deps directory. The installed checker itself uses Python's standard library.

## Rerun relevant checks

Run the current architecture check:

```powershell
python Tools/Skills/omdb-architecture/scripts/check_architecture.py --project . --strict --json
python verification/project-organization/test_architecture_skill.py -v
```

For the exact migration snapshot comparison:

```powershell
python verification/project-organization/verify_structure.py
```

That snapshot comparison intentionally fails after later legitimate scene edits. It is evidence for this migration, not a permanent prohibition on changing assets. Unity verification entry points and their side effects are documented in the skill's references/verification.md. OrganizeProject.cs and FinalizeOrganization.cs are one-time migration tools; do not rerun them as routine tests.

before/ contains the scripts, metadata, documentation and active verification helpers as they were before this task. baseline.json maps every old script path to its new path/GUID and records serialized asset hashes; level-progress.diff records the main behavior extraction.
