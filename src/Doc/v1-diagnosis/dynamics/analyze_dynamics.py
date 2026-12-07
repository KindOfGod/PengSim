"""Audit minute traces, directional order and the wall-free 24h trajectory. Requires NumPy.

The directional null permutes each bird's nonzero step directions without
replacement over its moving minutes. It preserves stops and direction counts.
It is a sequence diagnostic, not another collision-respecting simulation.
"""
import argparse
import csv
import re
from pathlib import Path

import numpy as np


N = 3160
DIRECTIONS = ((1, 0), (1, 1), (0, 1), (-1, 0), (-1, -1), (0, -1))
FIELDS = ("step", "peng_id", "peng_pos_q", "peng_pos_r", "neighbors", "rule", "walk_j",
          "core_c", "forecast_core_error_k", "spent_j", "cooling_w", "reserve_j")


def load_run(folder, interval, steps):
    summary = (folder / "summary.txt").read_text(encoding="utf-8-sig")
    expected_moves = int(re.search(r"Moves: (\d+)", summary)[1])
    assert f"Steps: {steps}/{steps} | Penguins: {N}" in summary
    files = list(folder.glob("logs/csv/*.csv"))
    assert len(files) == 1
    with files[0].open(encoding="utf-8-sig") as f:
        names = next(csv.reader(f))
        arr = np.loadtxt(f, delimiter=",", usecols=[names.index(field) for field in FIELDS])
    arr = arr.reshape(steps // interval + 1, N, len(FIELDS))
    data = dict(zip(FIELDS, np.moveaxis(arr, -1, 0)))
    assert np.all(data["step"] == np.arange(0, steps + 1, interval)[:, None])
    assert np.all(data["peng_id"] == np.arange(1, N + 1))
    for field in FIELDS[2:6]:
        data[field] = data[field].astype(int)
    if interval == 1:
        assert np.count_nonzero(data["walk_j"]) == expected_moves
    return data


def components(cells):
    todo = set(cells)
    sizes = []
    while todo:
        frontier = [todo.pop()]
        size = 0
        while frontier:
            q, r = frontier.pop()
            size += 1
            for dq, dr in DIRECTIONS:
                pos = (q + dq, r + dr)
                if pos in todo:
                    todo.remove(pos)
                    frontier.append(pos)
        sizes.append(size)
    return sizes


def positions_and_contacts(q, r, logged_neighbors):
    coords = list(zip(q.tolist(), r.tolist()))
    by_cell = {pos: i for i, pos in enumerate(coords)}
    assert len(by_cell) == N
    contacts = set()
    counts = [0] * N
    for i, (q0, r0) in enumerate(coords):
        for dq, dr in DIRECTIONS[:3]:
            j = by_cell.get((q0 + dq, r0 + dr))
            if j is not None:
                contacts.add(min(i, j) * N + max(i, j))
                counts[i] += 1
                counts[j] += 1
    assert np.array_equal(counts, logged_neighbors)
    return coords, contacts


def trace_rows(seed, data):
    dq, dr = (np.diff(data[field], axis=0) for field in ("peng_pos_q", "peng_pos_r"))
    move = (dq != 0) | (dr != 0)
    assert np.array_equal(move, data["walk_j"][1:] > 0)
    rules = data["rule"][1:]
    neighbors = data["neighbors"][:-1]
    paired = move[1:] & move[:-1]
    reversal = paired & (dq[1:] == -dq[:-1]) & (dr[1:] == -dr[:-1])
    straight = paired & (dq[1:] == dq[:-1]) & (dr[1:] == dr[:-1])
    per_direction = np.array([((dq == x) & (dr == y)).sum(axis=0) for x, y in DIRECTIONS])
    count = per_direction.sum(axis=0)
    assert np.array_equal(count, move.sum(axis=0))
    denominators = np.maximum(1, count * (count - 1))
    reverse_prob = (per_direction * np.roll(per_direction, 3, axis=0)).sum(axis=0) / denominators
    straight_prob = (per_direction * (per_direction - 1)).sum(axis=0) / denominators
    terminal_dq, terminal_dr = dq.sum(axis=0), dr.sum(axis=0)
    distance = np.sqrt(terminal_dq**2 + terminal_dr**2 - terminal_dq * terminal_dr)
    summary = dict(seed=seed, all_bird_minutes=move.size, moves=int(move.sum()),
                   consecutive_move_pairs=int(paired.sum()), reversals=int(reversal.sum()),
                   straight_pairs=int(straight.sum()),
                   reversals_if_permuted=np.sum(paired.sum(axis=0) * reverse_prob),
                   straight_pairs_if_permuted=np.sum(paired.sum(axis=0) * straight_prob),
                   net_distance_per_bird_cells=distance.mean(),
                   path_per_bird_cells=count.mean(), zero_move_birds=int((count == 0).sum()),
                   observed_core_min=data["core_c"][1:].min(), observed_core_max=data["core_c"][1:].max(),
                   forecasts_with_error=int(np.count_nonzero(data["forecast_core_error_k"][1:])),
                   positive_cooling_minutes=int(np.count_nonzero(data["cooling_w"][1:] > 0)),
                   mean_realized_j_per_bird=data["spent_j"][1:].sum(axis=0).mean())
    for rule in range(1, 5):
        selected = rules == rule
        summary[f"rule{rule}_bird_minutes"] = int(selected.sum())
        summary[f"rule{rule}_moves"] = int((selected & move).sum())
        summary[f"rule{rule}_reversals_as_second_step"] = int((selected[1:] & reversal).sum())
    summary["either_step_detour_reversals"] = int((reversal & ((rules[1:] == 2) | (rules[:-1] == 2))).sum())
    contact_frames = []
    for tick in range(121):
        _, contacts = positions_and_contacts(data["peng_pos_q"][tick], data["peng_pos_r"][tick],
                                             data["neighbors"][tick])
        contact_frames.append(contacts)
    # Pool later-trajectory baseline contact-time observations within a seed.
    # A pair may leave and return, so this is not uninterrupted bond survival.
    for lag in (1, 5, 15, 60):
        origins = range(30, 121 - lag)
        summary[f"contact_observations_lag{lag}"] = sum(len(contact_frames[t]) for t in origins)
        summary[f"contacts_again_lag{lag}"] = sum(len(contact_frames[t] & contact_frames[t + lag]) for t in origins)
    by_neighbors = []
    for k in range(7):
        mask = neighbors == k
        by_neighbors.append(dict(seed=seed, previous_frame_neighbors=k, bird_minutes=int(mask.sum()),
                                 moves=int((mask & move).sum()), detours=int((mask & (rules == 2)).sum()),
                                 social_moves=int((mask & (rules == 3)).sum())))
    return summary, by_neighbors


def long_rows(seed, data, short, hours):
    steps = 60 * hours
    # Equal initial footprint for every arena: central side-90 hexagon.
    for field in ("peng_pos_q", "peng_pos_r"):
        assert np.array_equal(data[field][:2] - (steps - 120), short[field][[0, 120]])
    for field in ("rule", "neighbors", "core_c", "reserve_j"):
        assert np.array_equal(data[field][:2], short[field][[0, 120]])
    times = []
    center = steps + 90
    for i, tick in enumerate(range(0, steps + 1, 120)):
        q, r, n = data["peng_pos_q"][i], data["peng_pos_r"][i], data["neighbors"][i]
        coords, _ = positions_and_contacts(q, r, n)
        cells = [pos for pos, k in zip(coords, n) if k >= 3]
        sizes, touching = components(cells), components(coords)
        radius = np.maximum.reduce((abs(q - center), abs(r - center), abs(q - r)))
        # All birds initially have at least steps + 1 rings to the wall.
        assert int(radius.max()) < center
        times.append(dict(seed=seed, minute=tick, dense_birds=len(cells), dense_groups=len(sizes),
                          mean_dense_group=len(cells) / len(sizes), largest_dense=max(sizes),
                          largest_touching=max(touching), touching_groups=len(touching),
                          minimum_distance_to_wall_cells=int(center - radius.max()),
                          core_min=data["core_c"][i].min(), core_max=data["core_c"][i].max(),
                          minimum_reserve_j=data["reserve_j"][i].min()))
    return times


def save(path, rows):
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--logs", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--week", action="store_true", help="add the paired seven-day extension")
    args = parser.parse_args()
    args.out.mkdir(exist_ok=True, parents=True)
    traces, neighbors, trajectories, week_trajectories = [], [], [], []
    for seed in range(41, 46):
        short = load_run(args.logs / "h2" / str(seed), 1, 120)
        summary, bins = trace_rows(seed, short)
        traces.append(summary)
        neighbors.extend(bins)
        long = load_run(args.logs / "h24" / str(seed), 120, 1440)
        trajectories.extend(long_rows(seed, long, short, 24))
        if args.week:
            week = load_run(args.logs / "h168" / str(seed), 120, 10080)
            for name in ("peng_pos_q", "peng_pos_r"):
                assert np.array_equal(week[name][:13] - 8640, long[name])
            for name in ("neighbors", "rule", "core_c", "reserve_j"):
                assert np.array_equal(week[name][:13], long[name])
            week_trajectories.extend(long_rows(seed, week, short, 168))
    save(args.out / "minute-traces.csv", traces)
    save(args.out / "moves-by-neighbors.csv", neighbors)
    save(args.out / "one-day.csv", trajectories)
    if week_trajectories:
        save(args.out / "one-week.csv", week_trajectories)
