"""Export GIFs from generated sprites and Unity-rendered labels; no sprite art is drawn here."""
import importlib.util
import json
import sys
from pathlib import Path
from PIL import Image

project = Path(__file__).resolve().parents[2]
reference = project / "_Reference/UI/KeyPressHint"
verification = project / "verification/key-press-hints"
processor_path = Path(r"C:\Users\Siganmorfu\.agents\skills\generate2dsprite\scripts\generate2dsprite.py")
spec = importlib.util.spec_from_file_location("sprite_processor", processor_path)
processor = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = processor
spec.loader.exec_module(processor)
timing = [310, 100, 200, 200]

blank_frames = [Image.open(reference / f"key-press-{i}.png").convert("RGBA") for i in range(1, 5)]
processor.save_transparent_gif(blank_frames, reference / "animation.gif", timing)

# Crop the same transparent padding from every Unity camera frame; retain pixel placement.
preview_frames = [Image.open(verification / f"preview-{i}.png").convert("RGBA").crop((80, 140, 1320, 280)) for i in range(4)]
processor.save_transparent_gif(preview_frames, reference / "key-hints-preview.gif", timing)
preview_frames[0].save(reference / "key-hints-preview.png")

meta_path = reference / "pipeline-meta.json"
meta = json.loads(meta_path.read_text(encoding="utf-8"))
meta["prompt"] = (reference / "prompt-used.txt").read_text(encoding="utf-8")
meta["duration"] = timing
meta["unity"] = {
    "animation": "Assets/Animation/KeyHints/KeyPressLoop.anim",
    "controller": "Assets/Animation/KeyHints/KeyPressLoop.controller",
    "prefabs": "Assets/Prefabs/Presentation/KeyHints",
    "face_label_y": [12, 6, -8, 6],
    "loop": True,
    "font": "Assets/Fonts/Naikai/NaikaiFont-Bold.ttf",
    "glyphs": ["left", "right", "up", "down", "Space", "E", "K", "J", "R"],
}
meta_path.write_text(json.dumps(meta, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
gif = Image.open(reference / "key-hints-preview.gif")
print(json.dumps({"frames": gif.n_frames, "size": gif.size, "loop": gif.info.get("loop"), "durations_ms": timing}))

