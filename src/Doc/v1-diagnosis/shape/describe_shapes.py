"""Summarize by seed; the four wind directions are repeated conditions on the same initial populations."""
import csv
import statistics
import sys
from pathlib import Path
from collections import defaultdict

root=Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).parent
with (root/'shape-runs.csv').open(encoding='utf-8-sig',newline='') as stream:
    runs=list(csv.DictReader(stream))
metrics=('group_count','included_birds','aspect_mean','aspect_median','elongated_count','orientable_wind_count',
         'aligned_30deg_count','aligned_30deg_fraction','axis_mean_offset_deg','axial_cos2','mean_downwind_skew',
         'positive_skew_fraction','skew_above_quarter_fraction','skew_below_minus_quarter_fraction',
         'aligned_skew_above_quarter_count','breadth_valid_count','downwind_narrower_20pct_fraction')
combined=[]
for pol in ('baseline','candidate'):
    for kind in ('dense','touching'):
        for cut in ('20','50'):
            sub=[r for r in runs if r['policy']==pol and r['definition']==kind and r['min_birds']==cut]
            for wind in ('150','210','270','330','calm','all_windy'):
                selected=[r for r in sub if (wind=='all_windy' and r['wind_from_deg']) or
                          (r['wind_from_deg'] or 'calm')==wind]
                row=dict(policy=pol,definition=kind,min_birds=cut,wind_from_deg=wind,run_count=len(selected))
                for metric in metrics:
                    by_seed=defaultdict(list)
                    for r in selected:
                        if r[metric]:
                            by_seed[r['seed']].append(float(r[metric]))
                    values=[statistics.mean(v) for v in by_seed.values()]
                    row[metric+'_seed_count']=len(values)
                    row[metric+'_mean']=statistics.mean(values) if values else None
                    row[metric+'_range_low']=min(values) if values else None
                    row[metric+'_range_high']=max(values) if values else None
                combined.append(row)
with (root/'shape-summary.csv').open('w',encoding='utf-8',newline='') as out:
    w=csv.DictWriter(out,fieldnames=combined[0].keys());w.writeheader();w.writerows(combined)
for row in combined:
    if row['min_birds']=='20' and row['definition']=='dense':
        selected=['group_count','aspect_mean','orientable_wind_count','aligned_30deg_fraction','mean_downwind_skew',
            'positive_skew_fraction','downwind_narrower_20pct_fraction']
        print(row['policy'],row['wind_from_deg'], ' '.join(
            ('--' if row[m+'_mean'] is None else f"{row[m+'_mean']:.3f} ({row[m+'_range_low']:.3f},{row[m+'_range_high']:.3f})") for m in selected))
