"""Reproduce the incubation benchmark's site bounds and audit its eight logged working frames per seed.

Usage: python check-budget.py <PengSim checkout>
The first table evaluates ThermalBalance.cs at the benchmark's initial mass. The second
reads the actual logs. Environment, physiological constants and hex direction convention
must be rechecked against the source before applying this calculation to another preset.
"""
import csv
import math
import statistics
import sys
from pathlib import Path


def metabolic_watts(mass, neighbors, upwind, moving):
    area = 0.1 * mass ** (2 / 3)
    wind = 7.1 * (0.25 if upwind else 1)
    cell_air = -18.6 + 0.16 * (36.9 + 18.6) * neighbors / 6
    evaporation = 5.76 * (mass / 25) ** (2 / 3)
    walking_heat = 0.8 * (8.52 * mass * 0.4) / 60 if moving else 0
    return area * (1.051 + 0.0726 * wind) * (36.9 - cell_air) + evaporation - walking_heat


def audit_log(path):
    temps = []
    cores = set()
    errors = set()
    cooling = set()
    frame_counts = {}
    exposure = {0: [], 6: []}
    with path.open(encoding="utf-8-sig", newline="") as stream:
        for row in csv.DictReader(stream):
            step = int(row["step"])
            if not step:
                continue
            frame_counts[step] = frame_counts.get(step, 0) + 1
            temps.append(float(row["cell_air_c"]))
            cores.add(float(row["core_c"]))
            errors.add(float(row["forecast_core_error_k"]))
            cooling.add(float(row["cooling_w"]))
            count = int(row["neighbors"])
            if count in exposure:
                exposure[count].append(float(row["metabolic_w"]) / float(row["mass_kg"]))
    if frame_counts != dict.fromkeys(range(15, 121, 15), 3160):
        raise ValueError(f"Unexpected sampling in {path}")
    return (len(temps), len(exposure[6]), min(temps), max(temps), sorted(cores), sorted(errors),
            sorted(cooling), statistics.mean(exposure[0]), statistics.mean(exposure[6]))


def main(checkout):
    print("k,standing_W_exposed,standing_W_sheltered (blank = impossible)")
    for k in range(7):
        unshielded = f"{metabolic_watts(30, k, False, False):.2f}" if k < 6 else ""
        shielded = f"{metabolic_watts(30, k, True, False):.2f}" if k > 0 else ""
        print(f"{k},{unshielded},{shielded}")
    for side in (90, 53):
        cells = 1 + 3 * side * (side - 1)
        density = 3160 / (cells * math.sqrt(3) / 2 * 0.4 ** 2)
        print(f"side {side}, {cells} placement cells, {density:.4f} birds/m²")
    for mass in (29.96, 30):
        allowed = [metabolic_watts(mass, k, upwind, moving) for k in range(7)
                   for upwind in (False, True) if (k > 0 or not upwind) and (k < 6 or upwind)
                   for moving in (False, True)]
        print(f"mass {mass:.2f} kg: desired [{min(allowed):.3f}, {max(allowed):.3f}] W")
    print("seed; rows, six neighbors, min/max air C, core C, forecast deviation K, cooling W, "
          "mean moving-or-stationary metabolic W/kg for 0 and 6 neighbors")
    for seed in range(41, 46):
        files = list((checkout / "logs" / "ancel-2008-study" / "field_padded" /
                      str(seed) / "logs" / "csv").glob("*.csv"))
        if len(files) != 1:
            raise ValueError(f"Expected exactly one field-preset file for seed {seed}")
        print(seed, audit_log(files[0]))


if __name__ == "__main__":
    main(Path(sys.argv[1]))
