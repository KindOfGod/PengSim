"""Randomize headings while preserving each bird's observed times of attempted movement.

Twenty independent null realizations per placement. Each minute reshuffles the
active birds and chooses a uniformly random *free* neighbor; a surrounded bird
stays. The same 121-ring buffer as the production run makes the wall unreachable.
This tests directional clustering at matched activity. It has no thermal model
and cannot serve as an energy-expenditure baseline.
"""
import argparse
import csv
import math
import random
from pathlib import Path

import numpy as np

from analyze_dynamics import N, DIRECTIONS, components, load_run


def random_heading(seed, replicate, initial, schedule):
    rng = random.Random((seed << 32) + replicate)
    positions = initial.copy()
    occupied = set(positions)
    blocked = 0
    for moving in schedule:
        order = moving.copy()
        rng.shuffle(order)
        for i in order:
            p = positions[i]
            q, r = p
            free = [(q + dx, r + dy) for dx, dy in DIRECTIONS if (q + dx, r + dy) not in occupied]
            if free:
                target = rng.choice(free)
                occupied.remove(p)
                occupied.add(target)
                positions[i] = target
            else:
                blocked += 1
    assert len(occupied) == N
    assert max(max(abs(q - 210), abs(r - 210), abs(q - r)) for q, r in positions) < 210
    dense = [p for p in occupied if sum((p[0] + x, p[1] + y) in occupied for x, y in DIRECTIONS) >= 3]
    sizes = components(dense)
    return dict(seed=seed, null_replicate=replicate, scheduled_moves=sum(map(len, schedule)),
                blocked_no_free_neighbors=blocked, dense_birds=len(dense), dense_groups=len(sizes),
                largest_dense=max(sizes, default=0), largest_touching=max(components(positions)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--logs", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--replicates", type=int, default=20)
    args = parser.parse_args()
    with args.output.open("w", encoding="utf-8", newline="") as out:
        writer = None
        for seed in range(41, 46):
            data = load_run(args.logs / "h2" / str(seed), 1, 120)
            initial = list(zip(data["peng_pos_q"][0].tolist(), data["peng_pos_r"][0].tolist()))
            schedule = [np.flatnonzero(frame > 0).tolist() for frame in data["walk_j"][1:]]
            for rep in range(1, args.replicates + 1):
                row = random_heading(seed, rep, initial, schedule)
                if writer is None:
                    writer = csv.DictWriter(out, fieldnames=row)
                    writer.writeheader()
                writer.writerow(row)
            out.flush()
            print(f"Finished {args.replicates} matched nulls, seed {seed}", flush=True)
