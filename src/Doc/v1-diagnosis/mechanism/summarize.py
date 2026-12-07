"""Verify paired initial ID positions and summarize controlled field-probe outputs.

Use Python 3.10+ and pass the directory produced by run-probe.ps1. The source of
each record is an actual run of PengSim.BL. Each seed is one replicate.
"""
import csv
import re
import sys
from collections import defaultdict
from pathlib import Path
from statistics import mean

root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent
scope = {
    'uniform':(-18.6,7.1,121),'cluster':(-18.6,7.1,121),
    'field':(-18.6,7.1,121),'original':(-18.6,7.1,121),
    'warm':(10.,0.,121),'mild':(-7.7,7.1,121),'cold':(-31.1,7.1,121),
    'safelong':(-18.6,7.1,721),'long':(-18.6,7.1,121),'switch':(-18.6,7.1,121),
    'pilotfield':(-18.6,7.1,121),'pilotmild':(-7.7,7.1,121),'pilotcold':(-31.1,7.1,121)}
fingerprints = {}
paired = {}
rows = []
for p in sorted(root.glob('*-*.csv')):
    match = re.fullmatch(r'([a-z0-9]+)-([a-z]+)-(\d+)\.csv',p.name)
    if not match:
        continue
    mode,case,seed = match.groups()
    temperature,wind_speed,margin = scope[case]
    with p.open(encoding='utf-8-sig',newline='') as stream:
        parts=list(csv.DictReader(stream))
    expected_end = 720 if case in ('cluster','safelong','long') or (mode=='original' and case=='uniform') else 120
    if case=='switch': expected_end=240
    if not parts or int(parts[-1]['tick'])!=expected_end:
        raise ValueError(f'Incomplete {p.name}')
    for row in parts:
        if row['mode']!=mode or row['seed']!=seed:
            raise ValueError(f'Run labels disagree: {p.name}')
        k = (row['distribution'],seed)
        if fingerprints.setdefault(k,row['placement_sha256']) != row['placement_sha256']:
            raise ValueError(f'Initial per-ID positions differ in {p.name}')
        casekey = ('cluster' if case=='cluster' else case)
        changed=case=='switch' and int(row['tick'])>=121
        row=dict(case=casekey,temperature_c=10.0 if changed else temperature,wind_ms=0.0 if changed else wind_speed,wind_from_degree=150,
                 initial_margin=margin,**row)
        paired[(mode,case,seed,row['tick'])]=row
        rows.append(row)
if not rows:
    raise ValueError('No inputs')
if len({(r['mode'],r['case'],r['seed']) for r in rows})!=135:
    raise ValueError('Incomplete 135-run design')
hashes=[]
for seed in range(101,106):
    observed=[]
    for case in ('field','cold','mild'):
        values=(root / f'trajectory-{case}-{seed}.txt').read_text(encoding='utf-8-sig').strip().split(',')
        if values[:3]!=['loose2demand',str(seed),'120'] or float(values[3])!=scope[case][0] or float(values[4])!=7.1:
            raise ValueError(f'Unexpected SHA metadata for {case} {seed}')
        if not re.fullmatch(r'[A-F0-9]{64}',values[5]):
            raise ValueError(f'Invalid SHA for {case} {seed}')
        observed.append(values[5])
        hashes.append(values)
    if len(set(observed))!=1:
        raise ValueError(f'Three-temperature invariance failed on seed {seed}')
if len(sys.argv)>2:
    dest=Path(sys.argv[2])
    with dest.open('w',encoding='utf-8',newline='') as stream:
        writer=csv.DictWriter(stream,fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)
    with (dest.parent / 'temperature-trajectories.csv').open('w',encoding='utf-8',newline='') as stream:
        writer=csv.writer(stream)
        writer.writerow(['mode','seed','ticks','temp_c','wind_ms','trajectory_sha256'])
        writer.writerows(hashes)
for mode,case,tick in sorted({(r['mode'],r['case'],int(r['tick'])) for r in rows}):
    if tick not in (120,720):continue
    subset=[r for r in rows if r['mode']==mode and r['case']==case and int(r['tick'])==tick]
    assert len(subset)==5
    summary=[]
    for field in ('dense_components','largest_dense','largest_touching','groups50plus','large_group_birds','moves','mean_spent_J_per_bird','time_mean_protection_w','min_wall_distance','largest120_members_retained'):
        values=[float(r[field]) for r in subset]
        summary.append(f'{mean(values):.2f}[{min(values):.2f},{max(values):.2f}]')
    print(mode,case,tick,*summary)
