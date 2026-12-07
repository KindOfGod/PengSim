"""Reproduce the paired PengSim edge experiment, one CSV row per independent run.

Run with Python 3.10+ next to inspect_edge.py. Expects the headless summary.txt
and logs/csv/*.csv under <experiments>/<arm>/<seed>. Every arm uses seeds 41–45.
A case is accepted only if its code, summary, logged populations, weather,
initial neighbor counts, and end tick agree. Checks the complete normalized
per-ID placement against every other arm with the same initial footprint.

Lengths are in nearest-neighbor spacings. Dense components contain adjacent
birds with three or more direct neighbors; isolated dense birds count as
one-member components. Their mean size weights components equally in each run.
Centroids represent all birds, using physical east/north axes. Downwind is the
centroid displacement projected opposite the meteorological wind-from bearing.
For calm runs its CSV cell is empty. Edge fractions have birds as denominator;
edge enrichment divides this fraction by the fraction of cells in the outer two
rings. All final metrics describe tick 120 only.
"""
import argparse
import csv
import math
import re
import statistics
import sys
from pathlib import Path

from inspect_edge import Map, analyze, hex_cells, hex_radius


ARMS = ("small_w", "large_w", "field_wall", "field_calm", "field_reverse",
        "field_padded", "field_padded_calm", "field_padded_reverse")
SEEDS = range(41, 46)
EDGE_RINGS = 2
LAST_TICK = 120
LOG_TICKS = range(0, LAST_TICK + 1, 15)


def constant_value(segment):
    parts = segment.split("z")
    if parts == ["0"]:
        return 0.0
    if len(parts) != 2 or parts[0] != "0":
        raise ValueError(f"experiment expects constant weather ({segment})")
    coefficient = parts[1].replace("n", "-", 1)
    return int(coefficient, 16) / 100


def read_settings(run_dir, arm, seed):
    summary = (run_dir / "summary.txt").read_text(encoding="utf-8-sig")
    header = re.search(r"^Steps: (\d+)/(\d+) \| Penguins: (\d+) \| Seed: (\d+)", summary, re.M)
    code = re.search(r"^Simulation code: (\w+)$", summary, re.M)
    expected_population = 96 if arm == "small_w" else 3160
    if (header is None or list(map(int, header.groups())) != [LAST_TICK, LAST_TICK, expected_population, seed]
            or code is None or "Reserve exhausted: False" not in summary):
        raise ValueError(f"incomplete or unexpected headless summary: {run_dir}")
    parts = code[1].split("y")
    sides = [int(value, 16) for value in parts[:3]]
    margin = int(parts[12], 16) if len(parts) == 13 else 0
    if (len(parts) not in (12, 13) or len(set(sides)) != 1
            or [int(value, 16) for value in parts[3:8]] != [expected_population, 0, 1, seed, LAST_TICK]
            or margin != (121 if "padded" in arm else 0) or parts[11] != "5z1Ez5z1"):
        raise ValueError(f"unexpected experimental parameters: {code[1]}")
    expected_inner_side = 16 if arm == "small_w" else 90
    if sides[0] - margin != expected_inner_side:
        raise ValueError(f"wrong initial footprint: {code[1]}")
    bearing, speed, temp = map(constant_value, parts[8:11])
    expected = ((270, 5, -25) if arm in ("small_w", "large_w") else
                (330 if "reverse" in arm else 150, 0 if "calm" in arm else 7.1, -18.6))
    if (bearing, speed, temp) != expected:
        raise ValueError(f"weather does not match arm {arm}: {code[1]}")
    return code[1], Map(sides[0], EDGE_RINGS), margin, expected_population, (bearing, speed, temp)


def check_raw_rows(path, map_, margin, weather):
    initial = {}
    seen_weather = set()
    seen_ticks = set()
    final_outermost_ring = final_outside_footprint = final_dense = 0
    with path.open(encoding="utf-8-sig", newline="") as stream:
        rows = csv.reader(stream)
        names = next(rows)
        tick, bird, q, r, neighbors, bearing, speed, temp = map(names.index, (
            "step", "peng_id", "peng_pos_q", "peng_pos_r", "neighbors",
            "env_wind_dir", "env_wind_speed", "env_temp"))
        for row in rows:
            seen_weather.add((row[bearing], row[speed], row[temp]))
            seen_ticks.add(row[tick])
            if row[tick] == "0":
                x, y = int(row[q]) - margin, int(row[r]) - margin
                inner_radius = map_.radius - margin
                if hex_radius(x - inner_radius, y - inner_radius) > inner_radius:
                    raise ValueError(f"initial bird outside declared footprint: {path}")
                initial[int(row[bird])] = (x, y)
            elif row[tick] == str(LAST_TICK):
                radius = hex_radius(int(row[q]) - map_.radius, int(row[r]) - map_.radius)
                final_outermost_ring += radius == map_.radius
                final_outside_footprint += radius > map_.radius - margin
                final_dense += int(row[neighbors]) >= 3
    if seen_ticks != set(map(str, LOG_TICKS)):
        raise ValueError(f"unexpected logged ticks: {path} {seen_ticks}")
    for values in seen_weather:
        if not all(math.isclose(float(measured), expected, abs_tol=1e-10)
                   for measured, expected in zip(values, weather)):
            raise ValueError(f"weather varies or differs from its code at {path}: {values}")
    return initial, final_outermost_ring, final_outside_footprint, final_dense


def run_row(experiments, arm, seed, matched):
    run_dir = experiments / arm / str(seed)
    code, map_, margin, population, weather = read_settings(run_dir, arm, seed)
    paths = list((run_dir / "logs" / "csv").glob("*.csv"))
    if len(paths) != 1:
        raise ValueError(f"expected exactly one CSV at {run_dir}; found {len(paths)}")
    data = analyze(paths[0], map_, 1)
    if data["last_tick"] != LAST_TICK or data["initial"]["tick"] != 0 or data["population"] != population:
        raise ValueError(f"incomplete simulation log at {run_dir}")
    by_id, outermost, outside, dense = check_raw_rows(paths[0], map_, margin, weather)
    inner_side = map_.side - margin
    reference = matched.setdefault((inner_side, seed), by_id)
    if by_id != reference:
        raise ValueError(f"initial per-ID coordinates do not match seed {seed} after translation at {run_dir}")
    initial, final = data["initial"], data["final"]
    drift = data["centroid_drift_cells"]
    components = final["dense_components"]
    return dict(
        arm=arm, seed=seed, simulation_code=code, population=population, map_side_cells=map_.side,
        initial_footprint_side_cells=inner_side, initial_margin_rings=margin,
        wind_from_degrees=weather[0], wind_speed_m_s=weather[1], air_temperature_c=weather[2],
        first_tick=0, last_tick=LAST_TICK, logged_frames=data["logged_frames"],
        edge_rings=map_.width, edge_cells=map_.edge_cells, map_cells=map_.cells,
        initial_edge_birds=initial["edge_birds"], final_edge_birds=final["edge_birds"],
        initial_edge_fraction=initial["edge_fraction"], final_edge_fraction=final["edge_fraction"],
        final_edge_enrichment=final["edge_enrichment"], outermost_ring_cells=6 * map_.radius,
        final_outermost_ring_birds=outermost, initial_footprint_cells=hex_cells(inner_side - 1),
        final_birds_outside_initial_footprint=outside, final_dense_birds=dense,
        final_dense_fraction=final["dense_fraction"], final_dense_components=components,
        final_mean_dense_component_birds=dense / components if components else None,
        final_largest_dense_component_birds=final["largest_dense_component"],
        final_largest_touching_component_birds=final["largest_touching_component"],
        initial_centroid_east_cells=initial["centroid_east"], initial_centroid_north_cells=initial["centroid_north"],
        final_centroid_east_cells=final["centroid_east"], final_centroid_north_cells=final["centroid_north"],
        centroid_displacement_east_cells=drift["east"], centroid_displacement_north_cells=drift["north"],
        centroid_displacement_downwind_cells=drift["downwind"])


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    here = Path(__file__).resolve().parent
    parser.add_argument("--experiments", type=Path, default=here / "experiments")
    parser.add_argument("--output", type=Path, default=here / "edge-by-seed.csv")
    parser.add_argument("--arms", nargs="+", choices=ARMS, default=ARMS)
    args = parser.parse_args()
    matched = {}
    rows = []
    for arm in args.arms:
        arm_rows = [run_row(args.experiments, arm, seed, matched) for seed in SEEDS]
        rows.extend(arm_rows)
        print(arm, flush=True)
        for key in ("final_edge_birds", "final_edge_enrichment", "final_dense_fraction",
                    "final_dense_components", "final_mean_dense_component_birds",
                    "final_largest_dense_component_birds", "final_largest_touching_component_birds",
                    "centroid_displacement_east_cells",
                    "centroid_displacement_north_cells", "centroid_displacement_downwind_cells",
                    "final_birds_outside_initial_footprint"):
            values = [row[key] for row in arm_rows if row[key] is not None]
            if values:
                print(f"  {key} {statistics.mean(values):.4f} [{min(values):.4f}, {max(values):.4f}]")
    with args.output.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)
    print(f"{len(rows)} complete verified runs written to {args.output}")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, OSError) as exc:
        sys.exit(str(exc))
