"""Prepare only the two requested NPCs and the shared beer; preserve Import originals."""
from pathlib import Path
import hashlib
import json
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
WORK = Path(__file__).resolve().parent
catalog = json.loads((WORK / 'source-verification.json').read_text(encoding='utf-8'))
manifest = []
families = [('Drunk', 'Assets/Import/角色/醉漢', '醉漢_{}.PNG', 128),
            ('AmitabhaSister', 'Assets/Import/角色/阿彌陀佛姐', 'bicycle_{}.PNG', 128)]


def record(source, target, image, crop=None):
    target.parent.mkdir(parents=True, exist_ok=True)
    image.save(target)
    origin = next(c for c in catalog if c['local'] == source.relative_to(ROOT).as_posix())
    manifest.append(dict(path=target.relative_to(ROOT).as_posix(),
                         source=origin['local'], source_url=origin['url'],
                         source_sha256=origin['sha256'], size=list(image.size),
                         crop=crop, pivot='BottomCenter', pixels_per_unit=64,
                         provenance='User-provided artwork; byte-verified against linked Drive originals.'))


for name, folder, pattern, height in families:
    sources = [ROOT / folder / pattern.format(i) for i in range(1, 9)]
    images = [Image.open(s).convert('RGBA') for s in sources]
    boxes = [im.getbbox() for im in images]
    # One common crop across the complete family preserves authored frame alignment.
    crop = (min(b[0] for b in boxes) - 4, min(b[1] for b in boxes) - 4,
            max(b[2] for b in boxes) + 4, max(b[3] for b in boxes) + 4)
    width = round((crop[2] - crop[0]) * height / (crop[3] - crop[1]))
    for index, (source, image) in enumerate(zip(sources, images), 1):
        target = ROOT / f'Assets/Art/Characters/NPCs/{name}/Frame{index:02d}.png'
        record(source, target, image.crop(crop).resize((width, height), Image.Resampling.LANCZOS), list(crop))

source = ROOT / 'Assets/Import/第二關/Beer.png'
record(source, ROOT / 'Assets/Art/Props/Beer.png',
       Image.open(source).convert('RGBA').resize((64, 64), Image.Resampling.LANCZOS))
(WORK / 'asset-manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding='utf-8')

sheet = Image.new('RGB', (1024, 320), (27, 30, 42))
draw = ImageDraw.Draw(sheet)
for row, (name, _, _, _) in enumerate(families):
    for frame in range(1, 9):
        im = Image.open(ROOT / f'Assets/Art/Characters/NPCs/{name}/Frame{frame:02d}.png')
        sheet.paste(im, ((frame-1)*128+(128-im.width)//2, row*160), im)
        draw.text(((frame-1)*128+4, row*160+139), f'{name} {frame}', fill='white')
sheet.save(WORK / 'npc-contact-sheet.png')
print('Prepared 16 NPC frames and one shared Beer sprite; Fart remains player-ability art.')
