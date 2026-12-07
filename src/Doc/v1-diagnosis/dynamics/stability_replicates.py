"""Reproduce the two-policy stability assessment for the five matched test seeds."""
import argparse
import subprocess
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor

from huddle_stability import analyze_pair, save


def run(job):
    folder, dll, seed, dotnet = job
    result = subprocess.run([dotnet, str(dll), "--thermal", "--ancel-2008", "--seed", str(seed),
                             "--headless", "--csv", "--log-interval", "1"],
                            cwd=folder, capture_output=True, text=True, check=True)
    if f"Steps: 120/120 | Penguins: 3160 | Seed: {seed}" not in result.stdout:
        raise ValueError(f"Incomplete run {folder}")
    (folder / "summary.txt").write_text(result.stdout, encoding="utf-8")


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--baseline-dll", required=True, type=Path)
    p.add_argument("--guarded-dll", required=True, type=Path)
    p.add_argument("--dotnet", default="dotnet")
    p.add_argument("--raw", required=True, type=Path, help="directory for replay logs")
    p.add_argument("--out", required=True, type=Path)
    p.add_argument("--existing-103", type=Path, help="parent of check-baseline and check-guarded for optional replay reuse")
    args = p.parse_args()
    folders, jobs = {}, []
    for seed in range(101, 106):
        for arm, dll in (("baseline", args.baseline_dll), ("guarded", args.guarded_dll)):
            if seed == 103 and args.existing_103:
                folder = args.existing_103 / f"check-{arm}"
            else:
                folder = args.raw / str(seed) / arm
                if not (folder / "summary.txt").exists():
                    if list(folder.glob("logs/csv/*.csv")):
                        raise ValueError(f"Existing incomplete log: {folder}")
                    folder.mkdir(parents=True, exist_ok=True)
                    jobs.append((folder, dll.resolve(), seed, args.dotnet))
            folders[seed, arm] = folder
    with ThreadPoolExecutor(max_workers=3) as executor:
        list(executor.map(run, jobs))
    all_local, all_tracks = [], []
    for seed in range(101, 106):
        local, tracks = analyze_pair(folders[seed, "baseline"], folders[seed, "guarded"])
        for rows, dest in ((local, all_local), (tracks, all_tracks)):
            dest.extend(dict(seed=seed, **r) for r in rows)
    args.out.mkdir(exist_ok=True, parents=True)
    save(args.out / "local-stability-by-seed.csv", all_local)
    save(args.out / "group-tracking-by-seed.csv", all_tracks)
