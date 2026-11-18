"""Exercise architecture safeguards using isolated projects, without touching Assets."""
import importlib.util
from pathlib import Path
import sys
import tempfile
import unittest
import uuid

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("omdb_guard", ROOT / "Tools/Skills/omdb-architecture/scripts/check_architecture.py")
GUARD = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(GUARD)


class ArchitectureSafeguards(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="omdb-skill-test-", dir=ROOT / "Temp")
        self.root = Path(self.temporary.name).resolve()
        assert self.root.is_relative_to((ROOT / "Temp").resolve())
        self.addCleanup(self.temporary.cleanup)
        for path, content in {
            "ProjectSettings/ProjectVersion.txt": "m_EditorVersion: 6000.5.5f1\n",
            "Docs/Architecture.md": "# OMDB architecture test fixture\n",
            "README.md": "# Over My Dead Body\n",
        }.items():
            self.write(path, content)
        self.script("Characters/Foo.cs", "using UnityEngine;\npublic class Foo : MonoBehaviour {}\n")
        for name in GUARD.REQUIRED_SYSTEMS:
            self.script("Characters/" + name + ".cs", "public class " + name + " {}")

    def write(self, relative, text):
        path = self.root / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")
        return path

    def script(self, relative, text, guid=None):
        path = self.write("Assets/Scripts/Runtime/" + relative, text)
        Path(str(path) + ".meta").write_text("fileFormatVersion: 2\nguid: " + (guid or uuid.uuid4().hex) + "\n", encoding="utf-8")
        return path

    def codes(self, field="errors"):
        return {item["code"] for item in GUARD.scan(self.root)[field]}

    def test_valid_component_has_no_diagnostics(self):
        self.assertEqual(self.codes(), set())
        self.assertEqual(self.codes("warnings"), set())

    def test_script_move_without_metadata_is_detected(self):
        source = self.root / "Assets/Scripts/Runtime/Characters/Foo.cs"
        target = self.root / "Assets/Scripts/Runtime/World/Foo.cs"
        target.parent.mkdir(parents=True)
        source.rename(target)
        self.assertTrue({"missing-script-meta", "orphan-meta"}.issubset(self.codes()))

    def test_duplicate_asset_identity_is_detected(self):
        guid = (self.root / "Assets/Scripts/Runtime/Characters/Foo.cs.meta").read_text().split("guid: ")[1].strip()
        self.script("Characters/Other.cs", "public class Other {}", guid)
        self.assertIn("duplicate-guid", self.codes())

    def test_runtime_editor_dependency_is_detected(self):
        self.script("Characters/BadEditor.cs", "using UnityEditor;\npublic class BadEditor {}")
        self.assertIn("runtime-editor-dependency", self.codes())

    def test_guarded_editor_dependency_is_allowed(self):
        self.script("Characters/Guarded.cs", "#if UNITY_EDITOR\nusing UnityEditor;\n#endif\npublic class Guarded {}")
        self.assertNotIn("runtime-editor-dependency", self.codes())

    def test_shared_code_naming_a_stage_implementation_is_reported(self):
        self.script("Stages/Day3/RoomPuzzle.cs", "public class RoomPuzzle {}")
        self.script("World/SharedThing.cs", "public class SharedThing { RoomPuzzle puzzle; }")
        self.assertIn("shared-to-stage-dependency", self.codes("warnings"))

    def test_null_serialized_script_is_detected(self):
        self.write("Assets/Scenes/Broken.unity", "%YAML 1.1\nMonoBehaviour:\n  m_Script: {fileID: 0}\n")
        self.assertIn("null-script-reference", self.codes())

    def test_retired_gameplay_type_is_detected(self):
        self.script("Characters/OldCaller.cs", "public class OldCaller { StageOneProgress progress; }")
        self.assertIn("retired-type-reference", self.codes())

    def test_migration_metadata_can_retain_old_type_name(self):
        self.script("Characters/LevelProgressController.cs", '[MovedFrom(true, "OverMyDeadBody", "Assembly-CSharp", "StageOneProgress")]\npublic class LevelProgressController {}')
        self.assertNotIn("retired-type-reference", self.codes())

    def test_removing_a_state_authority_is_detected(self):
        path = self.root / "Assets/Scripts/Runtime/Characters/CharacterAbilityController.cs"
        path.unlink()
        Path(str(path) + ".meta").unlink()
        self.assertIn("system-role-definition", self.codes())


if __name__ == "__main__":
    unittest.main()
