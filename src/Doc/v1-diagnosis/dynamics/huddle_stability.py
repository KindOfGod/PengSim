"""Compare local neighbor persistence and dense-group identity in matched minute logs.

Run beside analyze_dynamics.py with --baseline and --guarded pointing at
individual simulation folders containing summary.txt and logs/csv/*.csv.
"""
import argparse
import csv
from collections import Counter
from pathlib import Path

import numpy as np

from analyze_dynamics import N, DIRECTIONS, load_run

START, END = 30, 120


def graph(q, r):
    positions = list(zip(q.tolist(), r.tolist()))
    lookup = {p: i for i, p in enumerate(positions)}
    assert len(lookup) == N
    return np.array([[lookup.get((x + dx, y + dy), -1) for dx, dy in DIRECTIONS]
                     for x, y in positions], dtype=int)


def external_rim(q, r):
    """Occupied cells sharing an edge with exterior-connected empty space."""
    x, y = q - q.min() + 2, r - r.min() + 2
    clear = np.ones((x.max() + 3, y.max() + 3), dtype=bool)
    clear[x, y] = False
    exterior = np.zeros_like(clear)
    exterior[[0, -1], :] = True
    exterior[:, [0, -1]] = True
    while True:
        before = exterior[1:-1, 1:-1]
        reached = (before | exterior[2:, 1:-1] | exterior[2:, 2:] | exterior[1:-1, 2:] |
                   exterior[:-2, 1:-1] | exterior[:-2, :-2] | exterior[1:-1, :-2]) & clear[1:-1, 1:-1]
        if np.array_equal(before, reached):
            break
        before[:] = reached
    return np.logical_or.reduce([exterior[x+dx, y+dy] for dx, dy in DIRECTIONS])


def local_metrics(name, data, graphs, exterior):
    q, r, n = [data[k] for k in ("peng_pos_q", "peng_pos_r", "neighbors")]
    results = []
    for label, lo, hi in (("sparse_0_2", 0, 2), ("dense_exposed_3_5", 3, 5), ("enclosed_6", 6, 6),
                          ("dense_external_rim", 3, 5)):
        for lag in (1, 5, 15):
            ticks = steps = same = continuous = contacts = 0
            for t in range(START, END + 1 - lag):
                mask = (n[t] >= lo) & (n[t] <= hi)
                if label == "dense_external_rim":
                    mask &= exterior[t]
                focal, slot = np.where(mask[:, None] & (graphs[t] >= 0))
                partner = graphs[t][focal, slot]
                ticks += mask.sum()
                steps += np.count_nonzero(mask & (data["walk_j"][t + 1] > 0))
                contacts += len(focal)
                intact = np.ones(len(focal), dtype=bool)
                for later in range(t + 1, t + lag + 1):
                    dq = q[later, focal] - q[later, partner]
                    dr = r[later, focal] - r[later, partner]
                    adjacent = np.maximum.reduce((abs(dq), abs(dr), abs(dq - dr))) == 1
                    intact &= adjacent
                same += adjacent.sum()
                continuous += intact.sum()
            results.append(dict(arm=name, origin_min=START, latest_origin_min=END-lag,
                                lag_min=lag, focal_class=label, focal_bird_observations=ticks,
                                moved_next_min=steps, next_min_move_fraction=steps / ticks,
                                initial_neighbor_id_observations=contacts, adjacent_at_lag=same,
                                at_lag_fraction=same / contacts, continuously_adjacent=continuous,
                                continuously_adjacent_fraction=continuous / contacts))
    return results


def group_ids(adj):
    todo = set(np.flatnonzero((adj >= 0).sum(axis=1) >= 3))
    groups = []
    while todo:
        group = {todo.pop()}
        growing = list(group)
        while growing:
            i = growing.pop()
            for j in adj[i]:
                if j in todo:
                    todo.remove(j)
                    group.add(j)
                    growing.append(j)
        groups.append(group)
    return sorted(groups, key=lambda group: min(group))


def displacement(data, members_a, t, members_b, end):
    a, b = list(members_a), list(members_b)
    dq, dr = (data[key][end, b].mean() - data[key][t, a].mean()
              for key in ("peng_pos_q", "peng_pos_r"))
    return float(np.sqrt(dq*dq + dr*dr - dq*dr))


def track(name, data, graphs):
    # Non-overlapping quarter-hour intervals; Jaccard matching is symmetric and
    # considers all dense components at both ends (the cutoff applies at origin).
    out = []
    for t in range(START, END, 15):
        a = group_ids(graphs[t])
        b = group_ids(graphs[t+15])
        label = {bird: j for j, group in enumerate(b) for bird in group}
        scores = np.zeros((len(a), len(b)))
        for i, group in enumerate(a):
            overlap = Counter(label[k] for k in group if k in label)
            for j, common in overlap.items():
                scores[i, j] = common / (len(group) + len(b[j]) - common)
        for i, group in enumerate(a):
            if len(group) < 10:
                continue
            j = int(scores[i].argmax())
            score = scores[i, j]
            row = dict(arm=name, origin_min=t, lag_min=15, origin_group_min_id=min(group)+1,
                       origin_members=len(group), best_endpoint_members=len(b[j]), best_jaccard=score,
                       mutual_at_least_half=False, origin_members_in_best_endpoint_fraction=
                       len(group & b[j]) / len(group), group_centroid_cells=None, shared_id_centroid_cells=None)
            if (score >= .5 and scores[:,j].max() == score and
                    np.count_nonzero(scores[:, j] == score) == 1 and np.count_nonzero(scores[i] == score) == 1):
                shared = group & b[j]
                row.update(mutual_at_least_half=True,
                           group_centroid_cells=displacement(data, group, t, b[j], t+15),
                           shared_id_centroid_cells=displacement(data, shared, t, shared, t+15))
            out.append(row)
    return out


def save(path, rows):
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0])
        writer.writeheader()
        writer.writerows(rows)


def analyze_pair(baseline, guarded):
    initial = None
    local, tracks = [], []
    for arm, folder in (("baseline", baseline), ("guarded", guarded)):
        data = load_run(folder, 1, END)
        xy = np.stack((data["peng_pos_q"][0], data["peng_pos_r"][0]))
        if initial is None:
            initial = xy
        assert np.array_equal(initial, xy)
        graphs = {t: graph(data["peng_pos_q"][t], data["peng_pos_r"][t]) for t in range(START, END + 1)}
        for t, adj in graphs.items():
            assert np.array_equal((adj >= 0).sum(axis=1), data["neighbors"][t])
        exterior = {t: external_rim(data["peng_pos_q"][t], data["peng_pos_r"][t]) for t in graphs}
        assert all(not np.any(exterior[t] & (data["neighbors"][t] == 6)) for t in graphs)
        local.extend(local_metrics(arm, data, graphs, exterior))
        tracks.extend(track(arm, data, graphs))
    return local, tracks


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--guarded", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    local, tracks = analyze_pair(args.baseline, args.guarded)
    args.out.mkdir(exist_ok=True, parents=True)
    save(args.out / "local-stability.csv", local)
    save(args.out / "group-tracking.csv", tracks)
