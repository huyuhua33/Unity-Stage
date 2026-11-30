"""Normalise the user-provided Day 2 exports without changing Assets/Import."""
from pathlib import Path
from PIL import Image
import hashlib
import json

SOURCE = Path('Assets/Import/第二關')
ROOT = Path('Assets/Art/Day2')
OUTPUT = Path('verification/day2')
ROOT.mkdir(parents=True, exist_ok=True)
OUTPUT.mkdir(parents=True, exist_ok=True)
manifest = []


def save(image, relative, source, crop=None, pivot='BottomLeft'):
    path = ROOT / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    image.save(path)
    original = SOURCE / source
    manifest.append(dict(path=path.as_posix(), source=original.as_posix(),
                         source_sha256=hashlib.sha256(original.read_bytes()).hexdigest(),
                         size=list(image.size), crop=crop, pivot=pivot, pixels_per_unit=64,
                         provenance='User-provided imported artwork; deterministic crop/resize only.'))
    return path.as_posix()


foreground = [Image.open(SOURCE / ('背景/' + name + '.png')).convert('RGBA')
              for name in ['前景', '前景改變地形']]


def floor_profile(image):
    alpha = image.getchannel('A')
    heights = []
    for x in range(0, 10240, 40):
        top = 360
        for y in range(359, -1, -1):
            opaque = sum(alpha.getpixel((xx, y)) > 180 for xx in range(x, x + 40))
            if opaque < 26:
                break
            top = y
        heights.append(min(80, round((360 - top) / 40) * 40))
    return heights


floors = [floor_profile(im) for im in foreground]
# Pixel-aligned platform pieces visible in the imported foreground. Height is the
# top above the source baseline; base is the supporting sidewalk height.
prop_data = [
    ('Training Left', 360, 600, 240, 80),
    ('Training Wire Stand', 600, 920, 200, 80),
    ('Training Right', 920, 1160, 240, 80),
    ('West Cabinet', 2000, 2480, 360, 80),
    ('Narrow Cabinet', 2960, 3040, 200, 40),
    ('Bridge Approach Stand', 3640, 3880, 240, 80),
    ('East Cabinet', 4920, 5160, 320, 80),
    ('Shop Small Stand', 5160, 5280, 160, 80),
    ('Shop Exit Stand', 6280, 6440, 160, 80),
    ('Wire Alley Stand', 7480, 7560, 240, 80),
    ('Sign Exit Post', 8800, 8840, 200, 80),
    ('Canopy Exit Post', 9600, 9640, 200, 80),
    ('Final Cabinet', 10080, 10240, 320, 80),
]
props = []
for name, left, right, top, base in prop_data:
    rect = (left, 360 - top, right, 360 - base)
    art = save(foreground[0].crop(rect), 'Props/' + name.replace(' ', '_') + '.png', '背景/前景.png', list(rect))
    props.append(dict(name=name, x=left, base=base, top=top, width=right-left, art=art))
    # The extracted object is drawn once, from its own reusable Prefab.
    for image in foreground:
        image.paste((0, 0, 0, 0), rect)

zones = [(2640, 3680, 'Raised Wire Road'), (5280, 6320, 'Shop Lowered Road'), (9640, 10080, 'Last Lowered Road')]
segments = []
for room in range(8):
    left, right = room * 1280, (room + 1) * 1280
    boundaries = sorted(set([left, right] + [v for a,b,_ in zones for v in [a,b] if left < v < right]))
    for index, (a,b) in enumerate(zip(boundaries, boundaries[1:])):
        zone = next((name for x,y,name in zones if a >= x and b <= y), None)
        item = dict(name=zone or f'Room {room+1:02d} Ground {index+1}', room=room,
                    x=a, width=b-a, variable=zone is not None)
        item['sober_art'] = save(foreground[0].crop((a,0,b,360)), f'Terrain/R{room+1:02d}_{index+1}_Sober.png', '背景/前景.png', [a,0,b,360])
        item['sober_floor'] = floors[0][a//40:b//40]
        if zone:
            item['drunk_art'] = save(foreground[1].crop((a,0,b,360)), f'Terrain/R{room+1:02d}_{index+1}_Drunk.png', '背景/前景改變地形.png', [a,0,b,360])
            item['drunk_floor'] = floors[1][a//40:b//40]
        segments.append(item)
    for layer, name in [('Sky', '背景'), ('Buildings', '中景')]:
        image = Image.open(SOURCE / ('背景/' + name + '.png')).convert('RGBA')
        save(image.crop((left,0,right,720)), f'Backgrounds/R{room+1:02d}_{layer}.png', '背景/' + name + '.png', [left,0,right,720])

save(Image.open(SOURCE/'背景/橋.png').convert('RGBA'), 'Props/Bridge.png', '背景/橋.png')
save(Image.open(SOURCE/'moving_cart.png').convert('RGBA'), 'Props/MovingCart.png', 'moving_cart.png', pivot='BottomCenter')
save(Image.open(SOURCE/'Beer.png').convert('RGBA').resize((64,64), Image.Resampling.LANCZOS), 'Props/Beer.png', 'Beer.png', pivot='BottomCenter')
save(Image.open(SOURCE/'思考泡泡.png').convert('RGBA').resize((640,256), Image.Resampling.LANCZOS), 'UI/ThoughtBubble.png', '思考泡泡.png', pivot='Center')

families = [('Cable200','通電障礙物/電線/200','cable-200'),
            ('Cable320','通電障礙物/電線/320','cable-320'),
            ('Cable560','通電障礙物/電線/560','cable-560'),
            ('Cable600','通電障礙物/電線/600','cable-600'),
            ('FallenSign','通電障礙物/招牌','fallen-sign'),
            ('FallenCanopy','通電障礙物/棚子','fallen-canopy'),
            ('SmallWire','通電障礙物/小電線','small-wire')]
for family, folder, prefix in families:
    for i in range(1,9):
        source = f'{folder}/{prefix}-{i:02d}.png'
        image = Image.open(SOURCE/source).convert('RGBA')
        if family == 'SmallWire':
            image = image.resize((40,40), Image.Resampling.LANCZOS)
        save(image, f'Hazards/{family}/Frame{i:02d}.png', source)

# These source rectangles are the unpowered obstacle poses in the complete map.
# Their native placement matches the separate animated exports.
placements = [
    ('Training Wire','Cable320',600,480,None),
    ('West Long Wire','Cable560',1440,640,None),
    ('Raised Short Wire','Cable200',2760,640,'Raised Wire Road'),
    ('Raised Long Wire','Cable600',3040,640,'Raised Wire Road'),
    ('Bridge Exit Wire','Cable600',4320,640,None),
    ('East Street Wire','Cable320',6960,640,None),
    ('Fallen Street Sign','FallenSign',7840,640,None),
    ('Alley Small Wire A','SmallWire',8080,520,None),
    ('Alley Small Wire B','SmallWire',8360,520,None),
    ('Fallen Shop Canopy','FallenCanopy',9120,640,None),
    ('Last Small Wire','SmallWire',9360,520,None),
]
reference = Image.open(SOURCE/'第二關.png').convert('RGBA')
hazards=[]
for index,(name,family,x,y,zone) in enumerate(placements):
    active = Image.open(ROOT/f'Hazards/{family}/Frame01.png')
    w,h=active.size
    off=save(reference.crop((x,y,x+w,y+h)), f'Hazards/Off/{name.replace(" ","_")}.png', '第二關.png', [x,y,x+w,y+h])
    hazards.append(dict(name=name,family=family,x=x,y=720-y-h,width=w,height=h,off_art=off,
                        zone=zone,phase=(index%4)*0.45))

data=dict(pixels_per_unit=64,width=10240,height=720,room_width=1280,room_count=8,
          segments=segments,props=props,hazards=hazards,
          bridge_sober=dict(x=3960,y=32),bridge_drunk=dict(x=4480,y=112),
          carts=[dict(name='West Ferry',x=22.0,top=1.875,travel=9.5,speed=2.0),
                 dict(name='Bridge Ferry',x=62.0,top=2.5,travel=7.5,speed=2.0),
                 dict(name='Sign Ferry',x=122.0,top=1.875,travel=15.75,speed=2.25),
                 dict(name='Canopy Ferry',x=142.0,top=1.875,travel=8.5,speed=2.0)])
settings=Path('Assets/Settings/Day2');settings.mkdir(parents=True,exist_ok=True)
# Art regeneration must retain the authored pickup and NPC reference positions.
layout_path = settings / 'Layout.json'
if layout_path.exists():
    authored = json.loads(layout_path.read_text(encoding='utf-8-sig'))
    for key in ('beers', 'npcs', 'ceiling_walls', 'route_steps', 'carts'):
        if key in authored:
            data[key] = authored[key]
    authored_props = {prop['name']: prop for prop in authored.get('props', [])}
    for prop in data['props']:
        previous = authored_props.get(prop['name'], {})
        if 'collision_width' in previous:
            prop['collision_width'] = previous['collision_width']
(OUTPUT/'layout.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
(settings/'Layout.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
(OUTPUT/'asset-manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print(f'Prepared {len(manifest)} PNG assets from imported Day 2 sources; maximum dimension {max(max(m["size"]) for m in manifest)} px.')
