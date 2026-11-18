"""Compare the original checked-out assets with the shared-player migration."""
from pathlib import Path
import hashlib
import json
import re

ROOT = Path(__file__).resolve().parents[2]
REPORT = Path(__file__).resolve().parent
BEFORE = REPORT / "before"
PLAYER = "ed0d963661ee1b748ae4d5bd3d05a501"
DAY2 = "3523ff0e02beee54f9e3d25d15f7c479"
OLD = (DAY2, "69b59812bf2453f47ba9b571cc9c9583")


def content(root, path):
    return (root / path).read_text(encoding="utf-8-sig")


def modifications(text):
    return {m[0]: m[2] if m[2] != "fileID: 0" else m[1].strip()
            for m in re.findall(r"propertyPath: (\S+)\n\s+value:([^\n]*)\n\s+objectReference: \{([^}]*)\}", text)}


def settings(root, scene):
    text = content(root, f"Assets/Scenes/{scene}.unity")
    blocks = re.split(r"(?=--- !u!)", text)
    player = next(b for b in blocks if "PrefabInstance:" in b and
                  re.search(r"m_SourcePrefab: \{fileID: 100100000, guid: (" + PLAYER + "|" + DAY2 + r"),", b))
    result = {"m_GravityScale": "2.9", "moveSpeed": "6", "acceleration": "80",
              "groundJumpSpeed": "12", "airJumpSpeed": "11.5", "coyoteTime": "0.1", "jumpBuffer": "0.12",
              "m_SortingOrder": "15", "initialLoadout": "fileID: 11400000, guid: 90d9b830173b68744b3f222175e4ca0b, type: 2"}
    if DAY2 in player:
        result.update(modifications(content(root, "Assets/Prefabs/Day2/Characters/Runner Day2.prefab")))
    result.update(modifications(player))
    keys = ["m_Name", "m_GravityScale", "moveSpeed", "acceleration", "groundJumpSpeed", "airJumpSpeed",
            "coyoteTime", "jumpBuffer", "m_SortingOrder", "initialLoadout", "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z"]
    return {key: result.get(key) for key in keys}


def main():
    scene_reports = []
    for scene in ("Day1", "Day2", "Day3", "JumpPractice", "SkillSandbox"):
        old, new = settings(BEFORE, scene), settings(ROOT, scene)
        assert old == new, (scene, old, new)
        scene_reports.append({"scene": scene, "effective_settings_preserved": True, "settings": new})
    unchanged = []
    for path in (BEFORE / "Assets/Scenes").glob("*.unity"):
        if path.name == "Day2.unity":
            continue
        assert path.read_bytes() == (ROOT / "Assets/Scenes" / path.name).read_bytes(), path.name
        unchanged.append(path.name)
    for path in (ROOT / "Assets").rglob("*"):
        if path.suffix not in (".prefab", ".unity", ".asset"):
            continue
        text = path.read_text(encoding="utf-8-sig")
        assert not any(g in text for g in OLD), f"Retired prefab referenced in {path}"
    base_before = content(BEFORE, "Assets/Prefabs/Runner.prefab")
    base_after = content(ROOT, "Assets/Prefabs/Runner.prefab")
    # Every root gameplay/physics component has exactly the original serialized data.
    before_sections = re.split(r"(?=--- !u!)", base_before)
    after_sections = re.split(r"(?=--- !u!)", base_after)
    by_header = {b.splitlines()[0]: b for b in after_sections if b.startswith("--- !u!")}
    preserved_components = 0
    for block in before_sections:
        if not block.startswith("--- !u!") or "m_GameObject: {fileID: 6549996341035015270}" not in block:
            continue
        assert block == by_header[block.splitlines()[0]], block.splitlines()[0]
        preserved_components += 1
    data = {"passed": True, "scenes": scene_reports, "unchanged_scenes": unchanged,
            "root_components_unchanged": preserved_components, "retired_prefab_references": 0,
            "opening_sha256": hashlib.sha256((ROOT / "Assets/Scenes/Opening.unity").read_bytes()).hexdigest()}
    (REPORT / "file-verification.json").write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    print(json.dumps(data, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
