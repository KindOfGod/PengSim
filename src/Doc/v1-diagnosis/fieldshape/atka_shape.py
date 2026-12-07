"""Exploratory area-moment analysis of LaRue et al.'s Atka Bay radar polygons."""
import argparse
import csv
import io
import math
import struct
import zipfile
from collections import defaultdict
from datetime import datetime
from pathlib import Path
from statistics import median

MONTH_DOIS = ("997715", "997704", "997719", "997703", "997702")


def records(archive):
    """Read paired ESRI polygon and DBF records in their native record order."""
    data = archive.read("sar_huddles.dbf")
    shapes = archive.read("sar_huddles.shp")
    n, header, reclen = struct.unpack_from("<IHH", data, 4)
    fields = [(data[i:i+11].split(b"\0")[0].decode(), data[i+16])
              for i in range(32, header-1, 32)]
    offset = 100
    for i in range(n):
        number, words = struct.unpack_from(">2i", shapes, offset)
        assert number == i+1
        start = offset+8
        offset = start+2*words
        assert struct.unpack_from("<i", shapes, start)[0] == 5
        n_parts, n_points = struct.unpack_from("<2i", shapes, start+36)
        breaks = [*struct.unpack_from(f"<{n_parts}i", shapes, start+44), n_points]
        pts_start = start+44+4*n_parts
        points = list(struct.iter_unpack("<dd", shapes[pts_start:pts_start+16*n_points]))
        row = data[header+i*reclen:header+(i+1)*reclen]
        assert row[0:1] == b" "
        meta = {}
        j = 1
        for field, length in fields:
            meta[field] = row[j:j+length].decode("utf-8").strip()
            j += length
        yield number, meta, [points[lo:hi] for lo, hi in zip(breaks, breaks[1:])]
    assert offset == len(shapes)


def polygon_moments(rings):
    # Translate before integrating to avoid subtracting squared polar coordinates.
    x0, y0 = rings[0][0]
    edges = []
    for ring in rings:
        assert ring[0] == ring[-1]
        vertices = [(x-x0, y-y0) for x, y in ring]
        for (x,y), (u,v) in zip(vertices,vertices[1:]):
            edges.append((x*v-u*y,x,y,u,v))
    twice_area = sum(c for c,*_ in edges)
    cx = sum(c*(x+u) for c,x,y,u,v in edges)/(3*twice_area)
    cy = sum(c*(y+v) for c,x,y,u,v in edges)/(3*twice_area)
    xx = sum(c*(x*x+x*u+u*u) for c,x,y,u,v in edges)/(6*twice_area)-cx*cx
    yy = sum(c*(y*y+y*v+v*v) for c,x,y,u,v in edges)/(6*twice_area)-cy*cy
    xy = sum(c*(2*x*y+x*v+u*y+2*u*v) for c,x,y,u,v in edges)/(12*twice_area)-cx*cy
    delta = math.hypot(xx-yy, 2*xy)
    aspect = math.sqrt((xx+yy+delta)/(xx+yy-delta))
    theta = 0.5*math.atan2(2*xy, xx-yy)
    # Degrees clockwise from the direction of increasing grid y. Axis has period 180.
    axis_grid = (90-math.degrees(theta)) % 180
    return abs(twice_area)/2, aspect, axis_grid, (x0+cx,y0+cy)


def skew_along(rings, center, bearing_grid):
    """Third central moment of polygon area projected onto a directed axis."""
    vx, vy = math.sin(math.radians(bearing_grid)), math.cos(math.radians(bearing_grid))
    sums = [0., 0., 0.]
    for ring in rings:
        shifted = [(x-center[0],y-center[1]) for x,y in ring]
        for (x,y), (u,v) in zip(shifted, shifted[1:]):
            cross = x*v-y*u
            a, b = x*vx+y*vy, u*vx+v*vy
            sums[0] += cross
            sums[1] += cross*(a*a+a*b+b*b)/6
            sums[2] += cross*(a**3+a*a*b+a*b*b+b**3)/10
    return (sums[2]/sums[0])/(sums[1]/sums[0])**1.5


def read_weather(folder):
    winds = {}
    for doi in MONTH_DOIS:
        data = (folder/f"penga-wind-{doi}.txt").read_text(encoding="utf-8-sig")
        for row in csv.DictReader(io.StringIO(data.split("*/",1)[1].strip()), delimiter="\t"):
            if row["dd [deg]"] and row["ff [m/s]"]:
                t = datetime.fromisoformat(row["Date/Time"])
                winds[t] = float(row["dd [deg]"]), float(row["ff [m/s]"])
    return winds


def axis_error(axis, wind):
    return abs((axis-wind+90) % 180 - 90)


def verify_moments():
    rect = [[(0.,0.),(4.,0.),(4.,2.),(0.,2.),(0.,0.)]]
    area,ar,bearing,center = polygon_moments(rect)
    assert area == 8 and math.isclose(ar,2.) and bearing == 90
    assert center == (2.,1.) and abs(skew_along(rect,center,90))<1e-10
    triangle = [[(0.,-1.),(4.,0.),(0.,1.),(0.,-1.)]]
    center = polygon_moments(triangle)[3]
    assert math.isclose(skew_along(triangle,center,90),2*math.sqrt(2)/5)
    assert math.isclose(skew_along(triangle,center,270),-2*math.sqrt(2)/5)
    for angle in (0,30,87,135):
        a = math.radians(angle)
        rotated = [[(x*math.cos(a)-y*math.sin(a), x*math.sin(a)+y*math.cos(a))
                    for x,y in rect[0]]]
        _,ratio,axis,_ = polygon_moments(rotated)
        assert math.isclose(ratio,2.) and axis_error(axis,90-angle)<1e-8


def write_rows(path, rows):
    with path.open("w",newline="",encoding="utf-8") as file:
        writer = csv.DictWriter(file,fieldnames=rows[0].keys())
        writer.writeheader()
        for row in rows:
            writer.writerow({k:round(v,5) if isinstance(v,float) else v for k,v in row.items()})


def summarize(rows, minimum_area, minimum_ratio):
    groups = defaultdict(list)
    for r in rows:
        if r["area_grid_m2"] >= minimum_area and r["aspect"] >= minimum_ratio:
            groups[r["utc_image"]].append(r)
    return {t: {"n":len(group),"median_error":median(r["error_deg"] for r in group),
                "median_cos2":median(math.cos(math.radians(2*r["error_deg"])) for r in group),
                "fraction_within_30":sum(r["error_deg"]<=30 for r in group)/len(group),
                "median_downwind_skew":median(r["downwind_skew"] for r in group)}
            for t,group in sorted(groups.items())}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("weather_dir", type=Path)
    parser.add_argument("--out",type=Path,default=Path(__file__).parent)
    args = parser.parse_args()
    verify_moments()
    winds = read_weather(args.weather_dir)
    rows = []
    with zipfile.ZipFile(args.archive) as z:
        assert b"Stereographic_South_Pole" in z.read("sar_huddles.prj")
        for number,meta,rings in records(z):
            if meta["colony"] != "Atka Bay":
                continue
            time = datetime.strptime(meta["image"][:19],"%Y-%m-%d-%H-%M-%S")
            nearby = min(winds,key=lambda t: abs((t-time).total_seconds()))
            wind,speed = winds[nearby]
            assert abs((nearby-time).total_seconds())<=5400 and speed>0 and wind<=360
            before, after = max(t for t in winds if t<=time), min(t for t in winds if t>=time)
            area,ratio,grid_axis,center = polygon_moments(rings)
            lon = float(meta["xcoord"])
            assert abs(math.degrees(math.atan2(*center))-lon)<0.012
            # EPSG:3031: x=rho*sin(lon), y=rho*cos(lon). True north follows
            # increasing rho, i.e. clockwise grid bearing lon (central meridian 0).
            true_axis = (grid_axis-lon)%180
            grid_wind_to = (wind+180+lon)%360
            rows.append(dict(record=number,utc_image=time.isoformat(),utc_weather=nearby.isoformat(),
                wind_from_deg=wind,wind_ms=speed,dt_min=(nearby-time).total_seconds()/60,
                wind_change_3h_deg=abs((winds[after][0]-winds[before][0]+180)%360-180),
                area_grid_m2=area,area_source_m2=float(meta["area"]),aspect=ratio,
                true_axis_deg=true_axis,error_deg=axis_error(true_axis,wind),
                error_before_deg=axis_error(true_axis,winds[before][0]),
                error_after_deg=axis_error(true_axis,winds[after][0]),
                downwind_skew=skew_along(rings,center,grid_wind_to)))
    args.out.mkdir(exist_ok=True,parents=True)
    write_rows(args.out/"atka-polygons.csv",rows)
    complete = defaultdict(list)
    for row in rows:
        complete[row["utc_image"]].append(row)
    main_dates = summarize(rows,100,1.3)
    dates = []
    for time,g in sorted(complete.items()):
        subset = main_dates.get(time,{})
        dates.append(dict(utc_image=time,utc_weather=g[0]["utc_weather"],wind_from_deg=g[0]["wind_from_deg"],
                    wind_ms=g[0]["wind_ms"],dt_min=g[0]["dt_min"],wind_change_3h_deg=g[0]["wind_change_3h_deg"],
                    n_total=len(g),aspect_all_median=median(r["aspect"] for r in g),
                    n_filtered=subset.get("n",0),median_angle_deg=subset.get("median_error",""),
                    fraction_within_30deg=subset.get("fraction_within_30",""),
                    median_downwind_skew=subset.get("median_downwind_skew","")))
    write_rows(args.out/"atka-acquisitions.csv",dates)
    thresholds = []
    for area in (0,25,50,100,200):
        for ratio in (1.,1.2,1.3,1.5):
            groups = summarize(rows,area,ratio)
            thresholds.append(dict(area_min_m2=area,aspect_min=ratio,n_polygons=sum(g["n"] for g in groups.values()),
                n_images=len(groups),median_image_median_error_deg=median(g["median_error"] for g in groups.values()),
                images_median_lt_30deg=sum(g["median_error"]<30 for g in groups.values()),
                images_median_gt_60deg=sum(g["median_error"]>60 for g in groups.values()),
                median_image_fraction_within_30=median(g["fraction_within_30"] for g in groups.values()),
                median_image_median_downwind_skew=median(g["median_downwind_skew"] for g in groups.values())))
    write_rows(args.out/"sensitivity.csv",thresholds)


if __name__ == "__main__":
    main()
