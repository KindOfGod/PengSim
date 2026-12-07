"""Plot every Atka polygon meeting the stated filters at all strong-wind acquisitions."""
import argparse
import csv
import math
import os
import zipfile
from collections import defaultdict
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

from atka_shape import polygon_moments, records


def font(size, bold=False):
    candidates = [Path(os.environ.get("WINDIR","C:/Windows"))/"Fonts"/("segoeuib.ttf" if bold else "segoeui.ttf"),
                  Path("/usr/share/fonts/truetype/dejavu")/("DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf")]
    return ImageFont.truetype(str(next(p for p in candidates if p.exists())),size)


def make_plot(archive, summary, out):
    selected = {}
    with summary.open(encoding="utf-8") as file:
        for r in csv.DictReader(file):
            if float(r["wind_ms"])>=10 and float(r["area_grid_m2"])>=100 and float(r["aspect"])>=1.3:
                selected[int(r["record"])] = r
    by_day = defaultdict(list)
    with zipfile.ZipFile(archive) as z:
        for number,meta,rings in records(z):
            if number in selected:
                r = selected[number]
                lon = math.radians(float(meta["xcoord"]))
                _,_,_,(cx,cy) = polygon_moments(rings)
                # Local true east and north are orthogonal unit vectors on the map.
                en = [[((x-cx)*math.cos(lon)-(y-cy)*math.sin(lon),
                        (x-cx)*math.sin(lon)+(y-cy)*math.cos(lon)) for x,y in ring] for ring in rings]
                by_day[r["utc_image"]].append((number,r,en))
    bg, ink, mute, lighten = "#ffffff", "#142a39", "#475e6a", "#dce6e9"
    sea, outline, axis, wind = "#c9e6e5","#2b696c","#135053","#9b3b14"
    if not by_day:
        raise ValueError("No matching polygons for the requested conditions.")
    if sum(map(len,by_day.values())) != len(selected):
        raise ValueError("Some selected polygons are missing from the archive.")
    scale = 2.7
    dates = sorted(by_day.items())
    # Keep one physical scale for every contour. Let the input determine row heights and column spacing.
    bounds = []
    max_half_width = 0
    for _, items in dates:
        vertices = [(e,n) for _,_,rings in items for ring in rings for e,n in ring]
        above = max(0, max(n for e,n in vertices)) * scale
        below = max(0, -min(n for e,n in vertices)) * scale
        bounds.append((above,below))
        max_half_width = max(max_half_width, max(abs(e) for e,n in vertices)*scale)
    step = math.ceil(max(200,2*max_half_width+34))
    data_left = math.ceil(350+max_half_width)
    width = max(1620, data_left+(max(map(len,by_day.values()))-1)*step+math.ceil(max_half_width)+50)
    tops = []
    top = 192
    for above,below in bounds:
        center_offset = math.ceil(max(90,above+15))
        label_offset = math.ceil(max(165,center_offset+below+12))
        tops.append((top,center_offset,label_offset))
        top += label_offset+48
    footer = top
    pic = Image.new("RGB",(width,footer+170),bg)
    d = ImageDraw.Draw(pic)
    def label(at, value, size=22, color=ink, bold=False, anchor="la"):
        d.text(at,value,font=font(size,bold),fill=color,anchor=anchor)
    label((45,21),"Beobachtete Huddle-Konturen bei starkem Stationswind",42,bold=True)
    label((46,88),f"Atka Bay  ·  {len(dates)} Aufnahmen mit passenden Konturen  ·  Wind ≥10 m/s, Fläche ≥100 m², Achsenverhältnis ≥1,3",23)
    label((46,130),"Nord ist oben. Jede Kontur ist einzeln zentriert. Die Linie zeigt die Hauptachse, die Zahl ihren Winkel zur Windachse.",22,mute)
    for (time,items),(top,center_offset,label_offset) in zip(dates,tops):
        d.line((45,top,width-50,top),fill=lighten,width=2)
        first = items[0][1]
        date,tm = time.split("T")
        ms = float(first["wind_ms"])
        label((47,top+15),f"{date[8:10]}.{date[5:7]}.{date[:4]}",29,bold=True)
        label((48,top+60),f"{tm[:5]} UTC   ·   {ms:.1f} m/s".replace(".",","),23)
        bearing = math.radians(float(first["wind_from_deg"])+180)
        ux,uy = math.sin(bearing),-math.cos(bearing)
        center = (89,top+133)
        length = 61
        start = (center[0]-ux*length/2,center[1]-uy*length/2)
        tip = (center[0]+ux*length/2,center[1]+uy*length/2)
        d.line((*start,*tip),fill=wind,width=5)
        d.polygon([tip,(tip[0]-ux*14-uy*7,tip[1]-uy*14+ux*7),
                        (tip[0]-ux*14+uy*7,tip[1]-uy*14-ux*7)],fill=wind)
        label((140,top+116),"Wind ins Lee",21,wind)
        for j,(number,row,en) in enumerate(sorted(items)):
            px,py = data_left+j*step,top+center_offset
            for ring in en:
                points = [(px+scale*e,py-scale*n) for e,n in ring]
                d.polygon(points,fill=sea,outline=outline,width=2)
            a = math.radians(float(row["true_axis_deg"]))
            dx,dy = math.sin(a),math.cos(a)
            projections = [e*dx+n*dy for ring in en for e,n in ring]
            low,high = min(projections),max(projections)
            d.line((px+scale*low*dx,py-scale*low*dy,px+scale*high*dx,py-scale*high*dy),
                   fill=axis,width=3)
            label((px,top+label_offset),f"{float(row['error_deg']):.0f}°",22,anchor="ma")
    d.line((45,footer,width-50,footer),fill=lighten,width=2)
    x,y=48,footer+43
    d.line((x,y,x+10*scale,y),fill=ink,width=4)
    for pos in (x,x+10*scale):
        d.line((pos,y-5,pos,y+5),fill=ink,width=3)
    label((x+10*scale+12,y-17),"10 m",22)
    label((210,footer+20),"0° = parallel, 90° = quer. Der Windpfeil gibt die Strömungsrichtung an. Messung in 10 m Höhe an der Neumayer-Station.",21,mute)
    label((47,footer+83),"Eigene Auswertung. Manuell kartierte SAR-Konturen aus LaRue et al. (2026), DOI 10.1002/rse2.70083.",20,mute)
    label((47,footer+117),"Wind aus Schmithüsen & Conrat (2026), PANGAEA.997715. Das Radar erfasst Gruppenflächen, keine individuellen Laufwege.",20,mute)
    pic.save(out,dpi=(150,150))


if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("archive",type=Path)
    p.add_argument("--table",type=Path,default=Path(__file__).with_name("atka-polygons.csv"))
    p.add_argument("--out",type=Path,default=Path(__file__).with_name("atka-strong-wind.png"))
    a=p.parse_args()
    make_plot(a.archive,a.table,a.out)
