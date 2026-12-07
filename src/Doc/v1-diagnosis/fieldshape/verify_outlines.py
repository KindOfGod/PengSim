"""Independently rasterize the filtered Atka polygons and check their exact-moment results.

Run beside atka_shape.py with the authors' zip and derived atka-polygons.csv as arguments.
"""
import csv
import math
import sys
import zipfile

import numpy as np
from matplotlib.path import Path

from atka_shape import records


def main():
    with open(sys.argv[2], encoding='utf-8', newline='') as stream:
        selected = {int(r['record']): r for r in csv.DictReader(stream)
                    if float(r['area_grid_m2']) >= 100 and float(r['aspect']) >= 1.3}
    checks = []
    with zipfile.ZipFile(sys.argv[1]) as archive:
        for number, meta, rings in records(archive):
            if number not in selected:
                continue
            row = selected[number]
            coords = np.vstack(rings)
            lo, hi = coords.min(axis=0), coords.max(axis=0)
            step = max(hi-lo)/400
            x, y = [np.arange(a+step/2, b, step) for a,b in zip(lo,hi)]
            gx, gy = np.meshgrid(x,y)
            points = np.column_stack((gx.ravel(), gy.ravel()))
            inside = np.zeros(len(points), dtype=bool)
            for ring in rings:
                inside ^= Path(np.array(ring)).contains_points(points)
            pos = points[inside]
            # At the south pole all longitudes converge. Local north points away from the pole.
            north = pos.mean(axis=0)
            north /= np.linalg.norm(north)
            east = np.array([north[1],-north[0]])
            cloud = pos-pos.mean(axis=0)
            en = np.column_stack((cloud @ east, cloud @ north))
            variance, axes = np.linalg.eigh(en.T @ en / len(en))
            aspect = math.sqrt(variance[1]/variance[0])
            angle = math.radians(float(row['wind_from_deg']))
            up = np.array([math.sin(angle),math.cos(angle)])
            offset = math.degrees(math.acos(min(1., abs(axes[:,1] @ up))))
            down = en @ -up
            skew = np.mean(down**3)/np.std(down)**3
            checks.append((abs(aspect-float(row['aspect'])),abs(offset-float(row['error_deg'])),
                           abs(skew-float(row['downwind_skew']))))
    if len(checks) != len(selected):
        raise ValueError(f'Could verify {len(checks)} of {len(selected)} selected polygons.')
    if not checks:
        print('No polygons satisfied the selection criteria.')
        return
    print(f'{len(checks)} polygons. Maximum absolute differences for aspect, angle in degrees, skew:')
    print(np.max(checks,axis=0))
    assert np.all(np.max(checks,axis=0) < [.02,.5,.02])


if __name__ == '__main__':
    main()
