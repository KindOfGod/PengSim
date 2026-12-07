"""Recompute area moments by horizontal slices in an independently derived EN frame."""
import argparse
import csv
import math
import zipfile
from pathlib import Path

from atka_shape import records, axis_error


def east_north_basis(lon,lat):
    # Independent finite differences of the spherical stereographic mapping.
    # Ellipsoidal EPSG:3031 changes radial scale but leaves these directions unchanged.
    def project(lon,lat):
        radius=math.tan(math.pi/4+lat/2)
        return (radius*math.sin(lon),radius*math.cos(lon))
    def unit(a,b):
        x,y=a[0]-b[0],a[1]-b[1]
        length=math.hypot(x,y)
        return x/length,y/length
    step=0.000001
    return (unit(project(lon+step,lat),project(lon-step,lat)),
            unit(project(lon,lat+step),project(lon,lat-step)))


def slices(rings):
    bounds=sorted({y for ring in rings for x,y in ring})
    edges=[(p,q) for ring in rings for p,q in zip(ring,ring[1:]) if p[1]!=q[1]]
    area=mx=my=mxx=mxy=myy=0
    for lo,hi in zip(bounds,bounds[1:]):
        half=(hi-lo)/2
        # Two Gauss-Legendre nodes integrate each cubic span exactly.
        for node in (-1/math.sqrt(3),1/math.sqrt(3)):
            y=(lo+hi)/2+node*half
            crossings=sorted(p[0]+(q[0]-p[0])*(y-p[1])/(q[1]-p[1])
                             for p,q in edges if min(p[1],q[1])<y<max(p[1],q[1]))
            assert len(crossings)%2==0
            for a,b in zip(crossings[::2],crossings[1::2]):
                da=(b-a)*half
                dx=(b*b-a*a)/2*half
                area+=da
                mx+=dx
                my+=y*da
                mxx+=(b**3-a**3)/3*half
                mxy+=y*dx
                myy+=y*y*da
    xx=mxx/area-(mx/area)**2
    yy=myy/area-(my/area)**2
    xy=mxy/area-mx*my/area**2
    # Independently solve the quadratic characteristic equation, then an eigenvector.
    mean=(xx+yy)/2
    delta=math.sqrt(max(0,mean*mean-xx*yy+xy*xy))
    big,small=mean+delta,mean-delta
    east,north=xy,big-xx
    return area, math.sqrt(big/small), math.degrees(math.atan2(east,north))%180


if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("archive",type=Path)
    p.add_argument("--table",type=Path,default=Path(__file__).with_name("atka-polygons.csv"))
    a=p.parse_args()
    with a.table.open(encoding="utf-8") as f:
        rows={int(r["record"]):r for r in csv.DictReader(f)}
    checks=[]
    with zipfile.ZipFile(a.archive) as z:
        for index,meta,rings in records(z):
            if index not in rows:
                continue
            ex,ny=east_north_basis(math.radians(float(meta["xcoord"])), math.radians(float(meta["ycoord"])))
            x0,y0=rings[0][0]
            local=[[((x-x0)*ex[0]+(y-y0)*ex[1], (x-x0)*ny[0]+(y-y0)*ny[1]) for x,y in ring]
                   for ring in rings]
            area,ratio,axis=slices(local)
            row=rows[index]
            checks.append((abs(area-float(row["area_grid_m2"])),abs(ratio-float(row["aspect"])),
                           axis_error(axis,float(row["true_axis_deg"])),abs(area-float(meta["area"]))))
    assert len(checks)==len(rows)
    maxima=tuple(max(col) for col in zip(*checks))
    assert all(v<1e-4 for v in maxima),maxima
    print(f"{len(checks)} polygons. Max absolute differences: area, ratio, bearing, source area = {maxima}")
