"""Compare the reference blockout with actual Unity solid collider coverage."""
import json
from pathlib import Path

ROOT = Path(__file__).parent
reference = json.loads((ROOT / 'reference.json').read_text(encoding='utf-8'))
expected = [list(row) for row in reference['solidRows']]

# Arrow-marked road cells are still supporting ground. Purple outline cells
# mark the conditional upper road strips present in the sober reference state.
for x in list(range(162, 174)) + list(range(182, 187)):
    expected[16][x] = '#'
for x in list(range(132, 157)) + list(range(241, 252)):
    expected[16][x] = '#'

# Preserve the existing movable/state-dependent bridge, as requested for other
# objects. Its one-way top supports these eight cells, rather than filling them.
bridge = {(x, 16) for x in range(100, 108)}
report = {}
for label in ('before', 'after'):
    path = ROOT / f'{label}-colliders.json'
    if not path.exists():
        continue
    actual = json.loads(path.read_text(encoding='utf-8'))['solidRows']
    missing, extra = [], []
    for y in range(18):
        for x in range(256):
            if (x, y) in bridge:
                continue
            if expected[y][x] == '#' and actual[y][x] != '#':
                missing.append([x, y])
            elif expected[y][x] != '#' and actual[y][x] == '#':
                extra.append([x, y])
    report[label] = dict(passed=not missing and not extra,
                         checkedCells=18 * 256 - len(bridge),
                         missingCount=len(missing), extraCount=len(extra),
                         missing=missing, extra=extra)

if (ROOT / 'after-colliders.json').exists():
    before = json.loads((ROOT / 'before-colliders.json').read_text(encoding='utf-8'))
    after = json.loads((ROOT / 'after-colliders.json').read_text(encoding='utf-8'))
    positions = {p['path']: p for p in after['placements']}
    changed = [p['path'] for p in before['placements'] if positions.get(p['path']) != p]
    report['placementsUnchanged'] = not changed
    report['changedPlacements'] = changed

report['scope'] = 'All 4600 fixed-collision grid samples, with the existing eight bridge support cells excluded. Sober road state; purple and arrow markers count as supporting road.'
(ROOT / 'grid-verification.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps({k: {a: b for a, b in v.items() if a not in ('missing', 'extra')} if isinstance(v, dict) else v for k, v in report.items()}, indent=2))

try:
    import matplotlib
    matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    from matplotlib.colors import ListedColormap
    labels = [label for label in ('before', 'after') if label in report]
    fig, axes = plt.subplots(len(labels) + 1, 1, figsize=(24, 2.4 + 1.7 * len(labels)), constrained_layout=True)
    base = [[1 if c == '#' else 0 for c in row] for row in expected]
    cmap = ListedColormap(['#252932', '#9299a8', '#ed645e', '#e4ae50', '#8d7bb3'])
    axes[0].imshow(base, cmap=cmap, vmin=0, vmax=4, interpolation='nearest')
    axes[0].set_title('Reference: fixed barriers and road support', loc='left')
    for ax, label in zip(axes[1:], labels):
        values = [row[:] for row in base]
        for x, y in report[label]['missing']:
            values[y][x] = 2
        for x, y in report[label]['extra']:
            values[y][x] = 3
        for x, y in bridge:
            values[y][x] = 4
        ax.imshow(values, cmap=cmap, vmin=0, vmax=4, interpolation='nearest')
        ax.set_title(f"{label.capitalize()}: {report[label]['missingCount']} missing (red), {report[label]['extraCount']} extra (amber)", loc='left')
    for ax in axes:
        ax.set_xticks([16 + 32 * i for i in range(8)], [f'Room {i + 1}' for i in range(8)])
        ax.set_yticks([])
        for x in range(32, 256, 32):
            ax.axvline(x - .5, color='#607080', lw=.6)
    fig.savefig(ROOT / 'comparison.png', dpi=120)
    plt.close(fig)
except ImportError:
    pass
