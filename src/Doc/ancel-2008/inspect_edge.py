"""Audit thermal PengSim CSVs on regular hexagonal maps, one frame at a time.

Boundary width counts rings inward including the outermost ring. The middle is
the concentric hex within floor(map_radius/2) steps of the map center. A dense
bird has at least three occupied edge-neighbors. Groups are connected components
of these dense birds, including singleton components. This definition describes
the simulation and does not identify huddles under a field survey protocol.

Per-cell occupancy is birds / available cells. Edge enrichment divides the
edge share of birds by the edge share of cells (1 under uniform placement).
Coordinates east/north are measured in cell spacings relative to map center.
Recent means give equal weight to the last --tail-frames logged frames, not
unobserved ticks. Replicates should be compared by independent seed, not row.
"""
import argparse
import csv
import json
import math
from collections import Counter, deque
from dataclasses import dataclass
from itertools import groupby
from pathlib import Path


OFFSETS = ((1, 0), (1, 1), (0, 1), (-1, 0), (-1, -1), (0, -1))


def hex_cells(radius):
    return 0 if radius < 0 else 1 + 3 * radius * (radius + 1)


def hex_radius(q, r):
    return max(abs(q), abs(r), abs(q - r))


@dataclass(frozen=True)
class Map:
    side: int
    width: int

    @property
    def radius(self):
        return self.side - 1

    @property
    def cells(self):
        return hex_cells(self.radius)

    @property
    def edge_cells(self):
        return self.cells - hex_cells(self.radius - self.width)

    @property
    def middle_cells(self):
        return hex_cells(self.radius // 2)


def component_sizes(cells):
    remaining = set(cells)
    sizes = []
    while remaining:
        frontier = [remaining.pop()]
        size = 0
        while frontier:
            q, r = frontier.pop()
            size += 1
            for dq, dr in OFFSETS:
                candidate = q + dq, r + dr
                if candidate in remaining:
                    remaining.remove(candidate)
                    frontier.append(candidate)
        sizes.append(size)
    return sorted(sizes, reverse=True)


def read_frames(path):
    needed = ('step', 'peng_id', 'peng_pos_q', 'peng_pos_r', 'neighbors', 'rule', 'env_wind_dir', 'env_wind_speed')
    with path.open(encoding='utf-8-sig', newline='') as stream:
        reader = csv.reader(stream)
        columns = next(reader, [])
        if not set(needed).issubset(columns):
            raise ValueError(f"{path}: missing columns {sorted(set(needed) - set(columns))}")
        step, identity, q, r, neighbors, rule, bearing, speed = [columns.index(name) for name in needed]
        previous_step = -1
        population = None
        for tick, frame in groupby(reader, lambda row: int(row[step])):
            if tick <= previous_step or (previous_step == -1 and tick != 0):
                raise ValueError(f"{path}: expected ordered frames starting at 0, found {tick}")
            positions = {}
            for row in frame:
                bird = int(row[identity])
                if bird in positions:
                    raise ValueError(f"repeated penguin ID {bird} at step {tick}")
                positions[bird] = ((int(row[q]), int(row[r])), int(row[neighbors]), int(row[rule]))
            if population is None:
                population = len(positions)
            if len(positions) != population or min(positions) != 1 or max(positions) != population:
                raise ValueError(f"population changed or IDs are not 1..N at step {tick}")
            yield tick, positions, float(row[bearing]), float(row[speed])
            previous_step = tick


def analyze_frame(map_, tick, positions, previous_positions, previous_step):
    occupied = {cell for cell, _, _ in positions.values()}
    if len(occupied) != len(positions):
        raise ValueError(f"duplicate occupied cell at step {tick}")
    n = len(positions)
    count_edge = count_middle = sum_radius = sum_q = sum_r = 0
    dense = set()
    rules = Counter()
    movements = {}
    for bird, (cell, logged_neighbors, rule) in positions.items():
        q, r = cell
        cq, cr = q - map_.radius, r - map_.radius
        radius = hex_radius(cq, cr)
        if radius > map_.radius:
            raise ValueError(f"off-map penguin {bird} at step {tick}; check --side")
        if previous_positions is not None:
            old_q, old_r = previous_positions[bird][0]
            if hex_radius(q - old_q, r - old_r) > tick - previous_step:
                raise ValueError(f"impossible displacement for penguin {bird} at step {tick}")
            if tick - previous_step == 1 and (q, r) != (old_q, old_r):
                counts = movements.setdefault(rule, Counter())
                counts['moves'] += 1
                counts['sum_dq'] += q - old_q
                counts['sum_dr'] += r - old_r
                old_radius = hex_radius(old_q - map_.radius, old_r - map_.radius)
                edge_cutoff = map_.radius - map_.width
                counts['entered_edge'] += old_radius <= edge_cutoff < radius
                counts['left_edge'] += radius <= edge_cutoff < old_radius
        count_edge += radius > map_.radius - map_.width
        count_middle += radius <= map_.radius // 2
        sum_radius += radius
        sum_q += cq
        sum_r += cr
        adjacent = sum((q + dq, r + dr) in occupied for dq, dr in OFFSETS)
        if adjacent != logged_neighbors:
            raise ValueError(f"logged neighbor count disagrees with final coordinates for ID {bird} at step {tick}")
        if adjacent >= 3:
            dense.add(cell)
        rules[rule] += 1
    sizes = component_sizes(dense)
    all_touching_sizes = component_sizes(occupied)
    edge_density = count_edge / map_.edge_cells
    interior_density = (n - count_edge) / (map_.cells - map_.edge_cells)
    return dict(
        tick=tick,
        edge_birds=count_edge,
        edge_fraction=count_edge / n,
        edge_occupancy=edge_density,
        interior_occupancy=interior_density,
        edge_enrichment=edge_density / (n / map_.cells),
        edge_to_interior_density=edge_density / interior_density if interior_density else None,
        middle_birds=count_middle,
        middle_enrichment=(count_middle / n) / (map_.middle_cells / map_.cells),
        mean_hex_distance_to_center=sum_radius / n,
        centroid_east=(sum_q - sum_r / 2) / n,
        centroid_north=math.sqrt(3) / 2 * sum_r / n,
        dense_fraction=len(dense) / n,
        dense_components=len(sizes),
        largest_dense_component=sizes[0] if sizes else 0,
        largest_touching_component=all_touching_sizes[0],
    ), rules, movements


def analyze(path, map_, tail_frames):
    initial = None
    previous_step = None
    previous_positions = None
    count = 0
    all_rules = Counter()
    all_movements = {}
    adjacent_intervals = 0
    tail = deque(maxlen=tail_frames)
    wind = set()
    for tick, positions, bearing, speed in read_frames(path):
        metrics, rules, movements = analyze_frame(map_, tick, positions, previous_positions, previous_step)
        if initial is None:
            initial = metrics
        else:
            all_rules.update(rules)
            adjacent_intervals += tick - previous_step == 1
            for rule, movement in movements.items():
                # Counter.update preserves negative axial movements.
                all_movements.setdefault(rule, Counter()).update(movement)
            wind.add((bearing, speed))
        tail.append(metrics)
        previous_positions, previous_step = positions, tick
        count += 1
    if initial is None:
        raise ValueError(f"{path}: empty CSV")
    final = tail[-1]
    east = final['centroid_east'] - initial['centroid_east']
    north = final['centroid_north'] - initial['centroid_north']
    downwind = None
    if len(wind) == 1:
        bearing, speed = next(iter(wind))
        if speed > 0:
            angle = math.radians(bearing)
            downwind = -east * math.sin(angle) - north * math.cos(angle)
    recent = {}
    for key in ('edge_fraction', 'edge_enrichment', 'middle_enrichment', 'mean_hex_distance_to_center',
                'dense_fraction', 'dense_components', 'largest_dense_component'):
        recent[key] = sum(frame[key] for frame in tail) / len(tail)
    if adjacent_intervals == count - 1:
        net_entries = sum(values['entered_edge'] - values['left_edge'] for values in all_movements.values())
        if final['edge_birds'] - initial['edge_birds'] != net_entries:
            raise ValueError('inconsistent boundary flux')
    rule_flux = {
        rule: dict(moves=counts['moves'], entered_edge=counts['entered_edge'], left_edge=counts['left_edge'],
                   east_displacement_cells=counts['sum_dq'] - counts['sum_dr'] / 2,
                   north_displacement_cells=math.sqrt(3) / 2 * counts['sum_dr'])
        for rule, counts in sorted(all_movements.items())
    }
    return dict(csv=str(path), side=map_.side, cells=map_.cells, edge_width=map_.width,
                edge_cells=map_.edge_cells, edge_cell_fraction=map_.edge_cells / map_.cells,
                middle_cells=map_.middle_cells, population=len(previous_positions),
                logged_frames=count, last_tick=final['tick'], initial=initial, final=final,
                recent=dict(first_tick=tail[0]['tick'], frames=len(tail), means=recent),
                centroid_drift_cells=dict(east=east, north=north, downwind=downwind),
                rules_at_logged_steps_excluding_placement=dict(sorted(all_rules.items())),
                movement_attribution=dict(one_tick_intervals=adjacent_intervals, by_rule=rule_flux))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('csv', nargs='+', type=Path)
    parser.add_argument('--side', type=int, required=True, help='side length A=B=C in cells')
    parser.add_argument('--edge-width', type=int, default=2, help='outer rings counted as edge (default 2)')
    parser.add_argument('--tail-frames', type=int, default=5, help='logged frames in recent average (default 5)')
    args = parser.parse_args()
    if not 1 <= args.edge_width < args.side or args.tail_frames < 1:
        parser.error('require 1 <= edge-width < side and tail-frames >= 1')
    map_ = Map(args.side, args.edge_width)
    for path in args.csv:
        try:
            print(json.dumps(analyze(path, map_, args.tail_frames), allow_nan=False))
        except (ValueError, OSError, IndexError) as error:
            parser.exit(2, f"{path}: {error}\n")


if __name__ == '__main__':
    main()
