"""Plot the experimentally observed wall-free coarsening. Requires Matplotlib and NumPy."""
import argparse
import csv
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
from matplotlib import pyplot as plt
import numpy as np


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trajectory_csv", type=Path)
    parser.add_argument("output_png", type=Path)
    args = parser.parse_args()
    with args.trajectory_csv.open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    seeds = sorted({int(row["seed"]) for row in rows})
    days = np.array(sorted({int(row["minute"]) for row in rows})) / 1440
    assert seeds == list(range(41, 46)) and days.size == 85 and days[-1] == 7
    color = "#006664"
    fig, axes = plt.subplots(1, 3, figsize=(12.8, 4.7))
    fig.subplots_adjust(left=.055, right=.985, bottom=.26, top=.79, wspace=.32)
    titles = (("dense_groups", "Number of dense groups"),
              ("mean_dense_group", "Mean birds per dense group"),
              ("largest_touching", "Birds in largest touching group"))
    for ax, (field, title) in zip(axes, titles):
        x = np.array([[float(r[field]) for r in rows if int(r["seed"]) == s] for s in seeds])
        for series in x:
            ax.plot(days, series, color="#83b9b6", alpha=.8, linewidth=.85)
        ax.plot(days, x.mean(axis=0), color=color, linewidth=2.2)
        ax.scatter([days[1], days[-1]], [x[:, 1].mean(), x[:, -1].mean()],
                   s=20, color=color, zorder=5, clip_on=False)
        ax.set_title(title, fontsize=11, loc="left", weight="bold", pad=9)
        ax.set_xlim(0, 7)
        ax.set_ylim(bottom=0)
        ax.set_xticks(range(8))
        ax.set_xlabel("Simulated days")
        ax.spines[["right", "top"]].set_visible(False)
        ax.spines[["left", "bottom"]].set_color("#637478")
        ax.grid(axis="y", color="#dce5e5", linewidth=.7)
    fig.text(.055, .93, "Group formation across seven simulated days",
             fontsize=18, weight="bold", color="#163437")
    fig.text(.055, .865, "3,160 penguins   ·   fixed incubation weather   ·   hard wall out of reach",
             fontsize=10, color="#3a5255")
    fig.text(.055, .105, "Thin lines show five individual runs (seeds 41–45). Dark lines show their mean. "
             "Dots mark 2 hours and 7 days. Observations every 2 hours.", fontsize=9, color="#283e40")
    fig.text(.055, .055, "Dense groups connect birds with ≥3 occupied neighbors. "
             "Touching groups connect all adjacent birds. Field huddles were identified visually.", fontsize=9,
             color="#283e40")
    fig.savefig(args.output_png, dpi=175, facecolor="white")
    plt.close(fig)
