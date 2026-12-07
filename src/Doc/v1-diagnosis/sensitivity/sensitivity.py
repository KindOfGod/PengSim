"""Reproduce the two-hour sensitivity study with the compiled PengSim viewer (Python 3.10+).

Usage: python sensitivity.py --viewer <PengSim.UI.dll> --dotnet <dotnet.exe> --output <new directory>
"""
import argparse
import csv
import hashlib
import itertools
import statistics
import struct
import subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

CASES = {
    'reference': [], 'radius0': ['--radius', '0'], 'horizon1': ['--horizon', '1'],
    'horizon20': ['--horizon', '20'], 'side60': ['--margin', '151'],
    'side53': ['--margin', '158'], 'side50': ['--margin', '161'], 'side45': ['--margin', '166'],
}
DIRECTIONS = ((1, 0), (1, 1), (0, 1), (-1, 0), (-1, -1), (0, -1))


def sizes(cells):
    remaining = set(cells)
    result = []
    while remaining:
        todo = [remaining.pop()]
        count = 0
        while todo:
            q, r = todo.pop()
            count += 1
            for dq, dr in DIRECTIONS:
                pos = (q + dq, r + dr)
                if pos in remaining:
                    remaining.remove(pos)
                    todo.append(pos)
        result.append(count)
    return sorted(result, reverse=True)


def analyze(file):
    trajectory = hashlib.sha256()
    initial = final = None
    protection_sum = 0
    errors = set()
    with file.open(encoding='utf-8-sig', newline='') as stream:
        rows = csv.DictReader(stream)
        for expected, (step, group) in enumerate(itertools.groupby(rows, lambda r: int(r['step']))):
            if step != 15 * expected:
                raise ValueError(f'Unexpected log interval at tick {step}')
            birds = sorted(group, key=lambda r: int(r['peng_id']))
            if [int(r['peng_id']) for r in birds] != list(range(1, 3161)):
                raise ValueError(f'Unexpected population at tick {step}')
            positions = [(int(r['peng_pos_q']), int(r['peng_pos_r'])) for r in birds]
            occupied = set(positions)
            if len(occupied) != 3160:
                raise ValueError(f'Duplicate position at tick {step}')
            for q, r in positions:
                trajectory.update(struct.pack('<HH', q, r))
            if step:
                protection_sum += statistics.mean(float(r['protection_w']) for r in birds)
                errors.update(abs(float(r['core_c']) - 36.9) for r in birds)
            if step in (0, 120):
                touching = sizes(occupied)
                dense = sizes(p for p, r in zip(positions, birds) if int(r['neighbors']) >= 3)
                if step == 0:
                    initial = dict(largest_initial=touching[0], dense_largest_initial=max(dense, default=0))
                else:
                    final = dict(largest_final=touching[0], dense_largest_final=max(dense, default=0),
                                 dense_groups=len(dense), dense_birds=sum(dense),
                                 remaining_j=statistics.mean(float(b['reserve_j']) for b in birds))
        if step != 120 or initial is None or final is None:
            raise ValueError('Incomplete run')
    return dict(**initial, **final, mean_metabolic_plus_walking_w=(60000000-final['remaining_j']) / 7200,
                mean_protection_w_eight_snapshots=protection_sum / 8,
                max_sampled_core_error=max(errors), trajectory_hash_nine_snapshots=trajectory.hexdigest())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--viewer', type=Path, required=True)
    parser.add_argument('--dotnet', default='dotnet')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--cases', nargs='+', choices=CASES, default=list(CASES))
    parser.add_argument('--seeds', type=int, nargs='+', default=list(range(41, 46)))
    args = parser.parse_args()
    viewer = args.viewer.resolve(strict=True)
    args.output.mkdir(parents=True, exist_ok=False)

    def run(job):
        case, seed = job
        folder = args.output / case / str(seed)
        folder.mkdir(parents=True)
        result = subprocess.run([args.dotnet, str(viewer), '--thermal', '--ancel-2008', '--seed', str(seed),
                                 '--headless', '--csv', '--log-interval', '15', *CASES[case]],
                                cwd=folder, check=True, capture_output=True, text=True)
        (folder / 'summary.txt').write_text(result.stdout, encoding='utf-8')
        files = list((folder / 'logs' / 'csv').glob('*.csv'))
        if len(files) != 1 or 'Steps: 120/120' not in result.stdout:
            raise ValueError(f'Incomplete run {case}/{seed}')
        return dict(case=case, seed=seed, **analyze(files[0]))

    with ThreadPoolExecutor(max_workers=3) as pool:
        data = list(pool.map(run, itertools.product(args.cases, args.seeds)))
    with (args.output / 'sensitivity.csv').open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=data[0].keys())
        writer.writeheader()
        writer.writerows(data)


if __name__ == '__main__':
    main()
