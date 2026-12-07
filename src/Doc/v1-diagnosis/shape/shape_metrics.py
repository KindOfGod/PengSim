"""Reproduce the geometry audit. Python 3.10+, standard library only.

python shape_metrics.py --logs LOG_ROOT --output OUT_DIR
python shape_metrics.py --test
"""
import argparse
import csv
import hashlib
import math
import statistics
import struct
from pathlib import Path

SQRT3 = math.sqrt(3)
OFFSETS = ((1,0),(1,1),(0,1),(-1,0),(-1,-1),(0,-1))
SEEDS = range(101,106)
WINDS = ('150','210','270','330','calm')
ASPECT_LIMIT = 1.2


def physical(q, r):
    """East, north in nearest-neighbor spacings; q,r are stored axial coordinates."""
    return q - r/2, r*SQRT3/2


def geometry(points, wind_from):
    n = len(points)
    east = sum(x for x, _ in points)/n
    north = sum(y for _, y in points)/n
    centered = [(x-east,y-north) for x,y in points]
    xx = sum(x*x for x,_ in centered)/n
    yy = sum(y*y for _,y in centered)/n
    xy = sum(x*y for x,y in centered)/n
    gap = math.hypot(xx-yy, 2*xy)
    large = (xx+yy+gap)/2
    small = max(0.,(xx+yy-gap)/2)
    # All measured groups contain two-dimensional support. Linear fixtures use infinite aspect.
    aspect = math.sqrt(large/small) if small > 1e-12 else math.inf
    bearing = None
    if gap > 1e-12 and large>0:
        angle = math.atan2(2*xy,xx-yy)/2
        bearing = (90-math.degrees(angle)) % 180
    angle_wind = skew = up_breadth = down_breadth = taper = None
    if wind_from is not None:
        radians = math.radians(wind_from)
        if bearing is not None:
            angle_wind = abs((bearing-wind_from+90)%180-90)
        # Meteorological input specifies the origin. Positive longitudinal coordinate points downwind.
        uv = [(-x*math.sin(radians)-y*math.cos(radians), x*math.cos(radians)-y*math.sin(radians))
              for x,y in centered]
        lengths = [u for u,_ in uv]
        var = sum(u*u for u in lengths)/n
        if var>1e-12:
            skew = sum(u**3 for u in lengths)/n/var**1.5
        # Secondary diagnostic: compare crosswind center-to-center extents of equal-length
        # slabs, excluding the terminal 10% at both ends. Require at least 3 birds per slab.
        low, high = min(lengths), max(lengths)
        span = high-low
        if span>1e-12:
            slabs = [[v for u,v in uv if a-1e-10 <= (u-low)/span <= b+1e-10]
                     for a,b in ((.1,.4),(.6,.9))]
            widths = [max(v)-min(v) if len(v)>=3 else None for v in slabs]
            up_breadth,down_breadth = widths
            if None not in widths and up_breadth>1e-10:
                taper = down_breadth/up_breadth
    return dict(centroid_east=east,centroid_north=north,pca_major_variance=large,pca_minor_variance=small,
                aspect_ratio=aspect,major_axis_bearing_deg=bearing,axis_offset_wind_deg=angle_wind,
                downwind_skewness=skew,upwind_slab_breadth=up_breadth,downwind_slab_breadth=down_breadth,
                down_up_breadth_ratio=taper)


def components(cells):
    unseen = set(cells)
    parts=[]
    while unseen:
        start=unseen.pop()
        group=[start]
        for q,r in group:
            for a,b in OFFSETS:
                nbr=q+a,r+b
                if nbr in unseen:
                    unseen.remove(nbr)
                    group.append(nbr)
        parts.append(group)
    return sorted(parts,key=lambda g:(-len(g),min(g)))


def read_run(path, degrees, speed):
    data={step:{} for step in (0,60,120)}
    with path.open(encoding='utf-8-sig',newline='') as stream:
        for row in csv.DictReader(stream):
            step=int(row['step'])
            if step not in data: raise ValueError(f'Unexpected tick {step}: {path}')
            bird=int(row['peng_id'])
            if bird in data[step]: raise ValueError(f'Duplicate ID {bird}: {path}')
            weather=(float(row['env_temp']),float(row['env_wind_dir']),float(row['env_wind_speed']))
            if not all(math.isclose(v,target,abs_tol=1e-10) for v,target in zip(weather,(-18.6,degrees,speed))):
                raise ValueError(f'Unexpected weather {path}')
            data[step][bird] = (int(row['peng_pos_q']),int(row['peng_pos_r']),int(row['neighbors']))
    for step,frame in data.items():
        if set(frame)!=set(range(1,3161)): raise ValueError(f'Missing bird ({step}): {path}')
        occupied={(q,r) for q,r,_ in frame.values()}
        if len(occupied)!=3160: raise ValueError(f'Duplicate occupancy: {path}')
        for q,r,neighbors in frame.values():
            if sum((q+a,r+b) in occupied for a,b in OFFSETS)!=neighbors:
                raise ValueError(f'Invalid contact count: {path}')
            if max(abs(q-210),abs(r-210),abs(q-r))>210:raise ValueError(f'Outside map: {path}')
    coords=b''.join(struct.pack('<HH',*data[0][i][:2]) for i in sorted(data[0]))
    return hashlib.sha256(coords).hexdigest(), data[120]


def mean(v):
    return statistics.fmean(v) if v else None


def summarize(groups,kind,cut,run):
    gs=[g for g in groups if g['definition']==kind and g['birds']>=cut]
    oriented=[g for g in gs if g['aspect_ratio']>=ASPECT_LIMIT and g['axis_offset_wind_deg'] is not None]
    skews=[g['downwind_skewness'] for g in gs if g['downwind_skewness'] is not None]
    skew_aligned=[g['downwind_skewness'] for g in oriented if g['axis_offset_wind_deg']<=30 and
                  g['downwind_skewness'] is not None]
    ratios=[g['down_up_breadth_ratio'] for g in gs if g['down_up_breadth_ratio'] is not None]
    return dict(**run,definition=kind,min_birds=cut,group_count=len(gs),included_birds=sum(g['birds'] for g in gs),
                aspect_mean=mean([g['aspect_ratio'] for g in gs]),aspect_median=statistics.median([g['aspect_ratio'] for g in gs]) if gs else None,
                elongated_count=sum(g['aspect_ratio']>=ASPECT_LIMIT for g in gs),
                relaxed_axis_fraction_30deg=mean([g['axis_offset_wind_deg']<=30 for g in gs if g['axis_offset_wind_deg'] is not None]),
                orientable_wind_count=len(oriented),axis_mean_offset_deg=mean([g['axis_offset_wind_deg'] for g in oriented]),
                aligned_30deg_count=sum(g['axis_offset_wind_deg']<=30 for g in oriented),
                aligned_30deg_fraction=mean([g['axis_offset_wind_deg']<=30 for g in oriented]),
                axial_cos2=mean([math.cos(2*math.radians(g['axis_offset_wind_deg'])) for g in oriented]),
                skew_valid_count=len(skews),mean_downwind_skew=mean(skews),positive_skew_fraction=mean([s>1e-10 for s in skews]),
                skew_above_quarter_fraction=mean([s>.25 for s in skews]),skew_below_minus_quarter_fraction=mean([s<-.25 for s in skews]),
                aligned_skew_above_quarter_count=sum(s>.25 for s in skew_aligned),
                breadth_valid_count=len(ratios),downwind_narrower_20pct_fraction=mean([r<=.8 for r in ratios]))


def write(path,rows):
    with path.open('w',encoding='utf-8',newline='') as stream:
        writer=csv.DictWriter(stream,fieldnames=rows[0].keys()); writer.writeheader(); writer.writerows(rows)


def audit(logs,out):
    per_group=[]
    per_run=[]
    matched={}
    for policy in ('baseline','candidate'):
        for wind in WINDS:
            speed=0. if wind=='calm' else 7.1
            bearing=150 if wind=='calm' else int(wind)
            for seed in SEEDS:
                run=dict(policy=policy,wind_from_deg=None if not speed else bearing,wind_ms=speed,seed=seed,tick=120)
                files=list((logs/policy/wind/str(seed)/'logs'/'csv').glob('*.csv'))
                if len(files)!=1: raise ValueError(f'Expected one CSV: {policy}/{wind}/{seed}')
                fingerprint,data=read_run(files[0],bearing,speed)
                if matched.setdefault(seed,fingerprint)!=fingerprint: raise ValueError('Unmatched initial coordinates')
                ids={(q,r):bird for bird,(q,r,_) in data.items()}
                groups=[]
                for kind in ('dense','touching'):
                    cells=({(q,r) for q,r,n in data.values() if n>=3} if kind=='dense' else set(ids))
                    for part in components(cells):
                        if len(part)<20: break
                        geom=geometry([physical(q-210,r-210) for q,r in sorted(part)],bearing if speed else None)
                        gs=dict(**run,definition=kind,min_id=min(ids[p] for p in part),birds=len(part),**geom)
                        groups.append(gs)
                    for cut in (20,50):
                        per_run.append(summarize(groups,kind,cut,run))
                per_group.extend(groups)
    out.mkdir(parents=True,exist_ok=True)
    write(out/'shape-groups.csv',per_group)
    write(out/'shape-runs.csv',per_run)


def tests():
    def close(a,b,tol=1e-7): assert abs(a-b)<tol,(a,b)
    # Six grid directions have equal physical spacing, and their bearings agree with thermal sensing.
    for p,bearing in zip(OFFSETS,[90,30,330,270,210,150]):
        x,y=physical(*p); close(math.hypot(x,y),1); close(math.degrees(math.atan2(x,y))%360,bearing)
    for bearing in [0,30,60,90,120,150]:
        r=math.radians(bearing)
        axis=(math.sin(r),math.cos(r)); cross=(math.cos(r),-math.sin(r))
        pts=[(300+3*math.cos(t)*axis[0]+math.sin(t)*cross[0],-400+3*math.cos(t)*axis[1]+math.sin(t)*cross[1])
             for t in (i*2*math.pi/60 for i in range(60))]
        g=geometry(pts,bearing); close(g['aspect_ratio'],3);close(g['axis_offset_wind_deg'],0);close(g['downwind_skewness'],0)
        close(geometry(pts,bearing+90)['axis_offset_wind_deg'],90)
        assert geometry(pts,None)['axis_offset_wind_deg'] is None
    # Tapered west tail gives positive skew for an easterly wind, negative on reversal.
    points=[(-i,j) for i in range(9) for j in range(-(9-i),10-i)]
    east_wind=geometry(points,90); west_wind=geometry(points,270)
    assert east_wind['downwind_skewness']>0 and east_wind['down_up_breadth_ratio']<.8
    close(east_wind['downwind_skewness'],-west_wind['downwind_skewness'])
    close(east_wind['down_up_breadth_ratio']*west_wind['down_up_breadth_ratio'],1)
    iso=geometry([(1,0),(-1,0),(0,1),(0,-1)],90)
    close(iso['aspect_ratio'],1); assert iso['major_axis_bearing_deg'] is None
    assert list(map(len,components({(0,0),(1,0),(1,1),(10,10)})))==[3,1]


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--test',action='store_true'); parser.add_argument('--logs',type=Path); parser.add_argument('--output',type=Path)
    args=parser.parse_args()
    tests()
    if args.test:
        print('Physical directions, rotated ellipses, round shape, mirrored taper, calm and components pass.')
    else:
        if not (args.logs and args.output): parser.error('Supply --logs and --output')
        audit(args.logs,args.output)
