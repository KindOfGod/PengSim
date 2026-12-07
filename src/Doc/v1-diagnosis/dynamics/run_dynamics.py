"""Reproduce the two-hour traces and longer wall-free runs with the production CLI."""
import argparse
import concurrent.futures
import subprocess
from pathlib import Path


def simulate(job):
    seed, steps, interval, margin, output, dll, dotnet = job
    directory = output / f"h{steps // 60}" / str(seed)
    summary = directory / "summary.txt"
    if summary.exists() and len(list(directory.glob("logs/csv/*.csv"))) == 1:
        if f"Steps: {steps}/{steps} | Penguins: 3160 | Seed: {seed}" in summary.read_text(encoding="utf-8"):
            return
    if summary.exists() or list(directory.glob("logs/csv/*.csv")):
        raise ValueError(f"Existing output in {directory}; choose a fresh directory.")
    args = [str(dotnet), str(dll), "--thermal", "--ancel-2008", "--seed", str(seed),
            "--steps", str(steps), "--side", str(90 + margin), "--margin", str(margin),
            "--headless", "--csv", "--log-interval", str(interval)]
    result = subprocess.run(args, cwd=directory, check=True, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, text=True)
    if f"Steps: {steps}/{steps} | Penguins: 3160 | Seed: {seed}" not in result.stdout:
        raise ValueError(result.stdout)
    summary.write_text(result.stdout, encoding="utf-8")
    print(f"Finished {steps} min, seed {seed}", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--viewer", type=Path, required=True)
    parser.add_argument("--dotnet", default="dotnet")
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--workers", type=int, default=3)
    parser.add_argument("--hours", type=int, nargs="+", choices=(2, 24, 168), default=(2, 24))
    args = parser.parse_args()
    jobs = [(seed, hours * 60, 1 if hours == 2 else 120, hours * 60 + 1,
             args.output.resolve(), args.viewer.resolve(), args.dotnet)
            for seed in range(41, 46) for hours in args.hours]
    for seed, steps, interval, margin, output, dll, dotnet in jobs:
        (output / f"h{steps // 60}" / str(seed)).mkdir(parents=True, exist_ok=True)
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.workers) as executor:
        list(executor.map(simulate, jobs))
