"""Preserve the supplied 512px registration; no generated or repainted art."""
import hashlib
import json
import shutil
from pathlib import Path
from PIL import Image, ImageDraw, ImageSequence

WORK = Path(__file__).resolve().parent
ROOT = WORK.parents[1]
backup = WORK / 'before'
if not backup.exists():
    paths = [ROOT / 'Assets/Prefabs', ROOT / 'Assets/Animation', ROOT / 'Assets/Scenes',
             ROOT / 'Assets/Scripts/Runtime', ROOT / 'Assets/Scripts/Editor', ROOT / 'Assets/Editor']
    for base in paths:
        for source in base.rglob('*'):
            if source.is_file():
                target = backup / source.relative_to(ROOT)
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(source, target)

manifest = []
sheet = Image.new('RGB', (8 * 160, 2 * 180), '#252534')
draw = ImageDraw.Draw(sheet)
for row, (source_family, target_family, prefix, gif_name) in enumerate([
    ('Electrocute', 'Electrocute', 'electrocute', 'animation.gif'),
    ('step-death', 'GlassDeath', 'step_death', 'preview.gif')]):
    base = ROOT / 'Assets/Import/角色/主角' / source_family
    gif = Image.open(base / gif_name)
    durations = [f.info['duration'] / 1000 for f in ImageSequence.Iterator(gif)]
    for index in range(1, 9):
        source = base / f'{prefix}_{index}.png'
        target = ROOT / 'Assets/Art/Characters/Protagonist' / target_family / source.name
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, target)
        image = Image.open(source).convert('RGBA')
        sheet.paste(image.resize((152, 152), Image.Resampling.LANCZOS), ((index-1)*160+4, row*180+23),
                    image.resize((152, 152), Image.Resampling.LANCZOS))
        draw.text(((index-1)*160+5, row*180+5), f'{target_family} {index}', fill='white')
        manifest.append(dict(source=source.relative_to(ROOT).as_posix(), target=target.relative_to(ROOT).as_posix(),
                             sha256=hashlib.sha256(source.read_bytes()).hexdigest(),
                             original_size=list(image.size), unchanged_pixels=True,
                             pivot='Center', pixels_per_unit=100, duration=durations[index-1]))
sheet.save(WORK / 'contact-sheet.png')
(WORK / 'asset-manifest.json').write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding='utf-8')
print('Prepared 16 byte-identical runtime frames; durations:', sorted(set(m['duration'] for m in manifest)))
