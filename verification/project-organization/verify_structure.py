"""Read-only validation against this task's pre-organization baseline."""
from pathlib import Path
import hashlib
import json
import re

ROOT = Path(__file__).resolve().parents[2]
REPORT = Path(__file__).resolve().parent


def main():
    baseline = json.loads((REPORT / "baseline.json").read_text(encoding="utf-8"))
    errors = []
    guids = set()
    for move in baseline["moves"]:
        old, new = ROOT / move["old"], ROOT / move["new"]
        if old.exists() or not new.is_file():
            errors.append("Unexpected script location: " + move["new"])
            continue
        meta = Path(str(new) + ".meta")
        match = re.search(r"^guid: (\w+)", meta.read_text(encoding="utf-8-sig"), re.M)
        if not match or match[1] != move["guid"] or match[1] in guids:
            errors.append("Script GUID mismatch: " + move["new"])
        else:
            guids.add(match[1])

    changed = []
    for path, expected in baseline["serializedAssets"].items():
        current = ROOT / path
        digest = hashlib.sha256(current.read_bytes()).hexdigest()
        if digest == expected:
            continue
        changed.append(path)
        before = REPORT / "before" / path
        if path != "Assets/Scenes/Day2.unity" or not before.is_file():
            errors.append("Unexpected authored asset change: " + path)
            continue
        expected_text = before.read_text(encoding="utf-8-sig").replace(
            "OverMyDeadBody.Day3Shuttle, Assembly-CSharp",
            "OverMyDeadBody.ShuttlePlatform2D, Assembly-CSharp",
        )
        if current.read_text(encoding="utf-8-sig") != expected_text:
            errors.append("Day2 changed beyond its four event type names.")

    for path in (ROOT / "Assets/Scripts").rglob("*.cs"):
        text = path.read_text(encoding="utf-8-sig")
        # The old names are intentionally retained only in MovedFrom attributes.
        code = re.sub(r"\[MovedFrom\([^\n]+\)\]", "", text)
        if any(re.search(r"\b" + old + r"\b", code) for old in baseline["renames"]):
            errors.append("Stale gameplay type reference: " + str(path.relative_to(ROOT)))

    result = {
        "passed": not errors,
        "movedScriptGuidsPreserved": len(guids),
        "serializedAssetsChecked": len(baseline["serializedAssets"]),
        "changedSerializedAssets": changed,
        "errors": errors,
    }
    print(json.dumps(result, indent=2))
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
