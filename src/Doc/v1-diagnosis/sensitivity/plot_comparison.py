"""Plot identical seed-103 birds under the ordinary policy and experimental policy.

python plot_comparison.py <baseline.csv> <experiment.csv> <output.png>
"""
import csv
import hashlib
import itertools
import math
import struct
import sys
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.lines import Line2D

from sensitivity import DIRECTIONS


def memberships(cells):
    remaining = set(cells)
    groups = []
    while remaining:
        group = [remaining.pop()]
        for q, r in group:
            for dq, dr in DIRECTIONS:
                pos = (q + dq, r + dr)
                if pos in remaining:
                    group.append(pos)
                    remaining.remove(pos)
        groups.append(group)
    return sorted(groups, key=len, reverse=True)


def sample(path):
    result = {}
    digest = hashlib.sha256()
    with path.open(newline='', encoding='utf-8-sig') as f:
        for expected, (tick, grouped) in enumerate(itertools.groupby(csv.DictReader(f), lambda row: int(row['step']))):
            assert tick == expected
            birds = sorted(grouped, key=lambda row: int(row['peng_id']))
            assert len(birds) == 3160
            xy = [(int(row['peng_pos_q']), int(row['peng_pos_r'])) for row in birds]
            for q, r in xy:
                # The probe serializes translated coordinates as unchecked C# ushorts.
                digest.update(struct.pack('<HH', (q-121) % 65536, (r-121) % 65536))
            if tick in (0, 30, 120):
                groups = memberships([pt for pt, bird in zip(xy, birds) if int(bird['neighbors']) >= 3])
                result[tick] = (xy, groups)
    assert tick == 120
    print(path.name, digest.hexdigest())
    return result


def main():
    base, trial = (sample(Path(f)) for f in sys.argv[1:3])
    assert base[0][0] == trial[0][0]
    all_cells = {pos for data in (base, trial) for positions, _ in data.values() for pos in positions}
    east_limit = max(abs(.4*(q-210-(r-210)/2)) for q,r in all_cells) + 2
    north_limit = max(abs(.4*math.sqrt(3)/2*(r-210)) for q,r in all_cells) + 2
    fig, axes = plt.subplots(2, 3, figsize=(10.5, 6.7))
    fig.subplots_adjust(left=.09, right=.985, bottom=.105, top=.86, wspace=.06, hspace=.23)
    colors = ['#b2bcc2', '#256b78', '#b94723']
    for row, data in enumerate((base, trial)):
        for col, tick in enumerate((0, 30, 120)):
            ax = axes[row, col]
            coords, groups = data[tick]
            dense = set(itertools.chain.from_iterable(groups))
            biggest = set(groups[0])
            ordered = [set(coords)-dense, dense-biggest, biggest]
            for layer, color in zip(ordered, colors):
                xy = [(0.4 * (q-210-(r-210)/2), 0.4 * math.sqrt(3)/2*(r-210)) for q, r in layer]
                if xy:
                    x, y = zip(*xy)
                    ax.scatter(x, y, s=1.5, c=color, marker='o', linewidths=0)
            ax.set(xlim=(-east_limit, east_limit), ylim=(-north_limit, north_limit),
                   aspect='equal', xticks=[], yticks=[])
            for spine in ax.spines.values():
                spine.set_color('#ccd8dc')
            ax.set_title(f'{tick} min   ·   largest dense group {len(biggest):,}', fontsize=10)
            if col == 0:
                ax.set_ylabel(('Existing rules', 'Thermal-gated search')[row], fontsize=11, weight='bold')
            if row == 1 and col == 2:
                end, bottom = east_limit-3, 3-north_limit
                ax.plot([end-10, end], [bottom, bottom], c='black', lw=1.8)
                ax.text(end-5, bottom+2,'10 m',ha='center',fontsize=8)
    fig.text(.09,.962,'How often a bird can search changes the groups it forms',fontsize=16,weight='bold')
    fig.text(.09,.918,'Same 3,160 starting birds and weather in both rows · seed 103 · whole colony shown at the same scale',fontsize=10)
    labels = ['0–2 occupied neighbors', 'Dense birds in other groups', 'Largest connected dense group']
    handles = [Line2D([], [], lw=0, marker='o', markersize=6, color=c, label=l) for l,c in zip(labels,colors)]
    fig.legend(handles=handles, loc='lower center', ncol=3, frameon=False, bbox_to_anchor=(.5,.025))
    fig.savefig(sys.argv[3], dpi=175)


if __name__ == '__main__':
    main()
