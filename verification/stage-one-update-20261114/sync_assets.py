import json
import hashlib
import shutil
import sys
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WORK = Path(__file__).resolve().parent

def destination(f):
    name, group = f['title'], f['group']
    art = Path('Assets/Art/StageOne')
    if name.lower().endswith('.gif'):
        return Path('_Reference/StageOne/Objects') / {'移動步道':'Walkway','轉椅':'SwivelChair','燈管':'Tube','樓梯2斷裂':'Stair2Broken'}[group] / name
    if group == 'reference': return art / 'Reference/StageOne.png'
    if group == 'root':
        if name in ['背景.png','前景通道開.png','前景通道未開.png','中景開燈.png','中景關燈.png']:
            return art / 'Background' / name
        return art / 'Objects' / ('紙箱.png' if name == '紙箱1.png' else name)
    if group == '樓梯': return art / 'Objects/Stairs' / ('樓梯 3.png' if name == '樓梯3.png' else name)
    return art / 'Objects' / {'移動步道':'Walkway','轉椅':'SwivelChair','燈管':'Tube','玻璃':'Glass','樓梯2斷裂':'Stairs/Stair2Broken'}[group] / name

catalog = json.loads((WORK/'drive-catalog.json').read_text(encoding='utf-8-sig'))
if sys.argv[1] == 'plan':
    plan=[]
    for f in catalog:
        p = destination(f)
        f['destination'] = p.as_posix()
        f['local_bytes'] = (ROOT/p).stat().st_size if (ROOT/p).exists() else None
        if f['local_bytes'] != int(f['size']): plan.append(f)
    (WORK/'sync-plan.json').write_text(json.dumps(plan,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps(plan,ensure_ascii=False,indent=2))
elif sys.argv[1] == 'download':
    refs=json.loads((WORK/'download-refs.json').read_text(encoding='utf-8-sig'))
    reports=[]
    for f in refs:
        rel=Path(f['destination']); target=ROOT/rel
        data=urllib.request.urlopen(f['download_url'],timeout=90).read()
        if len(data)!=int(f['size']): raise ValueError(f"Size mismatch: {rel}")
        old=target.read_bytes() if target.exists() else b''
        changed=data!=old
        if changed:
            if target.exists():
                backup=WORK/'before'/rel;backup.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(target,backup)
            target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(data)
        reports.append({k:f[k] for k in ['id','title','group','modified_time','destination'] } | {'changed':changed,'sha256':hashlib.sha256(data).hexdigest(),'bytes':len(data)})
        print(str(rel), 'updated' if changed else 'unchanged')
    (WORK/'sync-result.json').write_text(json.dumps(reports,ensure_ascii=False,indent=2),encoding='utf-8')
