# Build day4-throw.html from v3-head.html + v3-script.js + rooms/*.json (one file per room: map, brief and auto-play route)
import argparse, base64, json, glob, os, re
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument('--boss-only', type=Path, metavar='OUTPUT', help='Build the standalone three-stage encounter')
target = parser.parse_args().boss_only
target = target.resolve() if target else None
os.chdir(os.path.dirname(os.path.abspath(__file__)))
rooms, plans = [], {}
for f in sorted(glob.glob('rooms/*.json')):
    r = json.load(open(f, encoding='utf-8'))
    if target and not (r.get('chase') or r.get('arena') or r.get('dawn')):
        continue
    for k in ('tiles', 'drunk'):
        if k in r: assert len(r[k]) == 18 and len({len(l) for l in r[k]}) == 1 and len(r[k][0]) % 32 == 0, (f, k, [len(l) for l in r[k]])  # wide rooms are whole screens
    assert sum(l.count('P') for l in r['tiles']) == 1, (f, 'needs one P')
    plans[r['id']] = r.pop('plan'); rooms.append(r)
if not target:
    json.dump(rooms, open('rooms-v3.json', 'w', encoding='utf-8'), ensure_ascii=False)
    json.dump(plans, open('plans-v3.json', 'w', encoding='utf-8'), ensure_ascii=False)
head = open('v3-head.html', encoding='utf-8').read()
if target:
    title = '第四天・廖伯的末班車'
    head = re.sub(r'<link[^>]*href="https://fonts[^>]+>\s*', '', head)
    head = re.sub(r'<title>.*?</title>', f'<title>{title}</title>', head)
    header = f'''<header>
    <h1>{title}</h1>
    <nav class="seg" aria-label="選擇試玩段落">
      <button type="button" data-encounter="L4-C">① 追逐</button>
      <button type="button" data-encounter="L4-B">② 第一次交手</button>
      <button type="button" data-encounter="L4-B2">③ 進階戰</button>
    </nav>
  </header>'''
    head = re.sub(r'<header>.*?</header>', header, head, flags=re.S)
    head = head.replace('點這裡開始（鍵盤或觸控）', '開始追逐')
js = open('v3-script.js', encoding='utf-8').read()
sprites = json.loads(Path('sprites.json').read_text(encoding='utf-8'))
sprites['carriageWall'] = 'data:image/webp;base64,' + base64.b64encode(Path('carriage-wall.webp').read_bytes()).decode('ascii')
js = js.replace('/*ROOMS*/', json.dumps(rooms, ensure_ascii=False)).replace('/*SPRITES*/', json.dumps(sprites)).replace('/*PLANS*/', json.dumps(plans, ensure_ascii=False))
if not target:
    open('check.js', 'w', encoding='utf-8').write(js)
(target or Path('day4-throw.html')).write_text(head + '<script>\n' + js + '\n</script>\n', encoding='utf-8')
print(len(rooms), 'rooms:', ' '.join(r['id'] for r in rooms))
