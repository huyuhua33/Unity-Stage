"""Compare connector-authenticated raw files with existing imported originals."""
import concurrent.futures
import hashlib
import json
from pathlib import Path
import urllib.request

WORK = Path(__file__).resolve().parent
ROOT = WORK.parents[1]
refs = json.loads((WORK / 'download-refs.tmp.json').read_text(encoding='utf-8'))


def verify(item):
    data = urllib.request.urlopen(item['download_url'], timeout=45).read()
    target = ROOT / item['local']
    if len(data) != item['size']:
        raise ValueError('Downloaded size mismatch: ' + item['title'])
    existing = target.read_bytes()
    if data != existing:
        raise ValueError('Imported original differs from Drive: ' + item['local'])
    return {k: item[k] for k in ['id', 'title', 'url', 'local', 'size']} | {
        'sha256': hashlib.sha256(data).hexdigest(), 'byte_identical': True}


with concurrent.futures.ThreadPoolExecutor(max_workers=5) as executor:
    report = list(executor.map(verify, refs))
(WORK / 'source-verification.json').write_text(
    json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
(WORK / 'download-refs.tmp.json').unlink()
print(f'PASS: {len(report)} imported originals are byte-identical to the linked Drive files.')
