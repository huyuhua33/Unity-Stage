#!/usr/bin/env python3
"""Read-only OMDB structural checks. Standard library only; no Editor or scene mutation."""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import re
import sys

MODULES = {"Characters", "Levels", "World", "Cameras", "Flow", "Presentation", "Stages", "Debug", "Compatibility"}
OLD_TYPES = {"StageOneProgress", "StageOneZone", "Day3Shuttle"}
REQUIRED_SYSTEMS = {"CharacterAbilityController", "PlatformerInput", "PlatformerMotor", "LevelProgressController", "SceneFlowManager", "RoomCameraController", "CharacterDebugFlight"}
GUID = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.M)
SCRIPT_REF = re.compile(r"m_Script:\s*\{\s*fileID:\s*11500000,\s*guid:\s*([0-9a-fA-F]{32})")
NOISE = re.compile(r'//[^\n]*|/\*.*?\*/|@"(?:[^"]|"")*"|\$?"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])*\'', re.S)
KNOWN_STAGE_DEPENDENCIES = {("World/Pickups/Day3Bottle.cs", "Day3Sfx")}


def code_only(text: str) -> str:
    return NOISE.sub(lambda m: "\n" * m[0].count("\n"), text)


def find_project(start: Path) -> Path:
    for root in (start.resolve(), *start.resolve().parents):
        if (root / "Assets").is_dir() and (root / "ProjectSettings/ProjectVersion.txt").is_file() and (root / "Docs/Architecture.md").is_file():
            readme = root / "README.md"
            if readme.is_file() and "Over My Dead Body" in readme.read_text(encoding="utf-8-sig"):
                return root
    raise ValueError("Find the OMDB project containing Assets, ProjectVersion.txt and Docs/Architecture.md.")


def scan(root: Path) -> dict:
    errors, warnings, known = [], [], []

    def issue(collection: list, code: str, path: Path, message: str, line: int | None = None):
        item = {"code": code, "file": path.relative_to(root).as_posix(), "message": message}
        if line is not None:
            item["line"] = line
        collection.append(item)

    assets = root / "Assets"
    runtime = assets / "Scripts/Runtime"
    sources = sorted((assets / "Scripts").rglob("*.cs"))
    stage_types = {p.stem for p in (runtime / "Stages").rglob("*.cs")}
    declarations = {name: [] for name in REQUIRED_SYSTEMS}
    for path in sources:
        text = path.read_text(encoding="utf-8-sig")
        if not Path(str(path) + ".meta").is_file():
            issue(errors, "missing-script-meta", path, "Script has no .meta; import before verifying asset identity.")
        if not path.is_relative_to(runtime):
            continue
        relative = path.relative_to(runtime)
        module = relative.parts[0] if len(relative.parts) > 1 else None
        if module is None:
            issue(errors, "unclassified-runtime-script", path, "Place gameplay code in its responsibility module.")
        elif module not in MODULES:
            issue(warnings, "new-runtime-module", path, "Document the new module's ownership and update this map if intentional.")
        code = code_only(re.sub(r"\[MovedFrom\([^\n]+\)\]", "", text))
        for name in REQUIRED_SYSTEMS:
            if re.search(r"\bclass\s+" + name + r"\b", code):
                declarations[name].append(path)
        if module != "Compatibility":
            for old in OLD_TYPES:
                if re.search(r"\b" + old + r"\b", code):
                    issue(errors, "retired-type-reference", path, "Use the current shared type instead of " + old + ".")

        guard, stack = False, []
        for number, line in enumerate(code.splitlines(), 1):
            stripped = line.strip()
            if stripped.startswith("#if "):
                expression = stripped[4:].strip().replace("(", "").replace(")", "")
                terms = {term.strip() for term in expression.split("&&")}
                editor_only = expression == "UNITY_EDITOR" or ("||" not in expression and "UNITY_EDITOR" in terms)
                stack.append((guard, expression))
                guard = guard or editor_only
            elif stripped.startswith("#else") and stack:
                parent, expression = stack[-1]
                guard = parent or expression == "!UNITY_EDITOR"
            elif stripped.startswith("#elif ") and stack:
                guard = stack[-1][0] or stripped[6:].strip() == "UNITY_EDITOR"
            elif stripped.startswith("#endif") and stack:
                guard = stack.pop()[0]
            elif not guard and re.search(r"\bUnityEditor(?:\.|\s*;)", line):
                issue(errors, "runtime-editor-dependency", path, "Move Editor APIs to Editor code or guard import/use with UNITY_EDITOR.", number)

        if module not in {"Stages", "Compatibility"}:
            for dependency in sorted(stage_types):
                if dependency == path.stem or not re.search(r"\b" + re.escape(dependency) + r"\b", code):
                    continue
                if (relative.as_posix(), dependency) in KNOWN_STAGE_DEPENDENCIES:
                    known.append({"file": path.relative_to(root).as_posix(), "dependency": dependency})
                else:
                    issue(warnings, "shared-to-stage-dependency", path, "Shared code names stage implementation " + dependency + "; consider a contract or document this decision.")

    for name, paths in declarations.items():
        if len(paths) != 1:
            issue(errors, "system-role-definition", runtime, name + " must have one implementation; found " + str(len(paths)) + ". Update ownership rules if deliberately redesigned.")

    for path in (assets / "Editor").rglob("*.cs"):
        issue(warnings, "editor-code-outside-canonical-folder", path, "Group first-party Editor tooling under Assets/Scripts/Editor when appropriate.")

    definitions = {}
    for meta in assets.rglob("*.meta"):
        match = GUID.search(meta.read_text(encoding="utf-8-sig", errors="replace"))
        if not match:
            issue(errors, "malformed-guid", meta, "Expected a 32-character Unity GUID.")
            continue
        guid = match[1].lower()
        if guid in definitions:
            issue(errors, "duplicate-guid", meta, "GUID also occurs in " + definitions[guid].relative_to(root).as_posix())
        else:
            definitions[guid] = meta
        if not Path(str(meta)[:-5]).exists():
            issue(errors, "orphan-meta", meta, "Asset/folder absent; check for a move without its .meta.")

    serialized = [p for p in assets.rglob("*") if p.is_file() and p.suffix in {".unity", ".prefab", ".asset", ".controller", ".playable"}]
    unresolved = []
    for path in serialized:
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        if not text.startswith("%YAML"):
            continue
        if re.search(r"m_Script:\s*\{\s*fileID:\s*0\s*\}", text):
            issue(errors, "null-script-reference", path, "Serialized component has a null script reference.")
        for guid in set(SCRIPT_REF.findall(text)):
            guid = guid.lower()
            if not guid.startswith("0" * 16) and guid not in definitions:
                unresolved.append((path, guid))
    package_guids = set()
    if unresolved:
        for folder in [root / "Packages", root / "Library/PackageCache"]:
            for meta in folder.rglob("*.meta"):
                match = GUID.search(meta.read_text(encoding="utf-8-sig", errors="replace"))
                if match:
                    package_guids.add(match[1].lower())
    for path, guid in unresolved:
        if guid not in package_guids:
            issue(warnings, "unresolved-script-reference", path, "GUID " + guid + " was not resolved in Assets/Packages/PackageCache; resolve dependencies and inspect in Unity.")

    return {"project": str(root), "passed": not errors, "scriptFilesChecked": len(sources),
            "assetMetaFilesChecked": len(definitions), "serializedAssetsChecked": len(serialized),
            "errors": errors, "warnings": warnings, "knownDependencyExceptions": known,
            "limitations": "Static structural checks only; compilation and relevant behavior checks remain required."}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, default=Path.cwd())
    parser.add_argument("--json", action="store_true")
    parser.add_argument("--strict", action="store_true")
    args = parser.parse_args()
    try:
        result = scan(find_project(args.project))
    except (ValueError, OSError) as error:
        print(str(error), file=sys.stderr)
        return 2
    if args.json:
        print(json.dumps(result, ensure_ascii=True, indent=2))
    else:
        print(f"OMDB architecture: {len(result['errors'])} errors, {len(result['warnings'])} warnings; {result['scriptFilesChecked']} scripts checked.")
        for level in ("errors", "warnings"):
            for item in result[level]:
                print(f"{level.upper()} {item['file']}: {item['code']}: {item['message']}")
        print(result["limitations"])
    return 1 if result["errors"] or (args.strict and result["warnings"]) else 0


if __name__ == "__main__":
    raise SystemExit(main())
