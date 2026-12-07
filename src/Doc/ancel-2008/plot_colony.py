"""Plot initial and final logged frames from two PengSim runs. Requires matplotlib."""
import argparse
import csv
import math
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.collections import LineCollection
from matplotlib.lines import Line2D
from matplotlib.patches import Polygon, Rectangle

from inspect_edge import Map, OFFSETS, analyze_frame, read_frames


NORTH_SCALE = math.sqrt(3) / 2
SPACING_M = 0.40
INK = '#172d40'
LIGHT = '#697f91'
DENSE = '#a13d19'
PLACEMENT = '#24786c'
VIEW = '#9b7c42'
WALL_ZONE = '#f3e7d8'
WALL = '#415a70'


def xy(q, r):
    return q - r / 2, NORTH_SCALE * r


def outline(radius):
    """Convex hull of the union of the hex cells; exact hull for the ring of centers plus a cell."""
    centers = [xy(q * radius, r * radius) for q, r in OFFSETS]
    cell_radius = 1 / math.sqrt(3)
    cell = [(cell_radius * math.cos(math.radians(30 + a)), cell_radius * math.sin(math.radians(30 + a)))
            for a in range(0, 360, 60)]
    points = sorted(set((x + dx, y + dy) for x, y in centers for dx, dy in cell))

    def half(seq):
        hull = []
        for item in seq:
            while len(hull) >= 2:
                a, b = hull[-2], hull[-1]
                cross = (b[0] - a[0]) * (item[1] - a[1]) - (b[1] - a[1]) * (item[0] - a[0])
                if cross > 1e-8:
                    break
                hull.pop()
            hull.append(item)
        return hull
    hull = half(points)[:-1] + half(reversed(points))[:-1]
    return hull + hull[:1]


def perimeter_cells(radius):
    q, r = -radius, -radius
    for dq, dr in OFFSETS:
        for _ in range(radius):
            yield q, r
            q, r = q + dq, r + dr


def draw_wall(ax, radius):
    segments = []
    for q, r in perimeter_cells(radius):
        x, y = xy(q, r)
        for dq, dr in OFFSETS:
            qn, rn = q + dq, r + dr
            if max(abs(qn), abs(rn), abs(qn - rn)) <= radius:
                continue
            dx, dy = xy(dq, dr)
            mid = x + dx / 2, y + dy / 2
            tx, ty = -dy / (2 * math.sqrt(3)), dx / (2 * math.sqrt(3))
            segments.append([(mid[0] - tx, mid[1] - ty), (mid[0] + tx, mid[1] + ty)])
    ax.add_collection(LineCollection(segments, colors=WALL, linewidths=0.8, zorder=2))


def draw_polygon(ax, radius, **kwargs):
    ax.add_patch(Polygon(outline(radius), closed=True, **kwargs))


def read_run(path, side):
    initial = final = None
    for tick, positions, direction, speed in read_frames(path):
        final = tick, positions
        if initial is None:
            initial = final
    if final is None or initial is None or initial[0] != 0 or final[0] != 120:
        raise ValueError(f'Expected frames 0 and 120: {path}')
    with path.open(encoding='utf-8-sig', newline='') as source:
        first_row = next(csv.DictReader(source))
        temperature = float(first_row['env_temp'])
    map_ = Map(side, 2)
    frames = []
    for tick, positions in (initial, final):
        metrics, _, _ = analyze_frame(map_, tick, positions, None, None)
        dots = {False: [], True: []}
        for (q, r), adjacent, _ in positions.values():
            dots[adjacent >= 3].append(xy(q - map_.radius, r - map_.radius))
        frames.append((metrics, dots))
    return map_, len(initial[1]), temperature, speed, direction, frames


def scalebar(ax, bounds, distance_m):
    xl, xr, yb, yt = bounds
    length = distance_m / SPACING_M
    x = xl + .022 * (xr - xl)
    y = yb + .035 * (yt - yb)
    ax.plot([x, x + length], [y, y], color=INK, linewidth=1.65, solid_capstyle='butt', zorder=7)
    ax.text(x + length / 2, y + .018 * (yt - yb), f'{distance_m} m', ha='center',
            va='bottom', color=INK, fontsize=8)


def setup_axis(ax, bounds):
    ax.set_xlim(bounds[0], bounds[1])
    ax.set_ylim(bounds[2], bounds[3])
    ax.set_aspect('equal')
    ax.axis('off')


def draw_row(axes, name, path, side, margin):
    map_, n, temperature, speed, bearing, frames = read_run(path, side)
    radius = map_.radius
    placement_radius = radius - margin
    if not margin:
        extent_x, extent_y = radius + 1.4, radius * NORTH_SCALE + 1.45
    else:
        all_dots = [dot for _, colors in frames for group in colors.values() for dot in group]
        extent_x = max(max(abs(x) for x, _ in all_dots) + 3, placement_radius + 5)
        extent_y = max(max(abs(y) for _, y in all_dots) + 3, NORTH_SCALE * placement_radius + 5)
    detail = -extent_x, extent_x, -extent_y, extent_y

    context = axes[0]
    context_extent = radius + max(2, radius * .07)
    setup_axis(context, (-context_extent, context_extent, -context_extent, context_extent))
    draw_polygon(context, radius, facecolor='#edf2f5', edgecolor=WALL, linewidth=1.2)
    draw_polygon(context, placement_radius, facecolor='#d8ece6', edgecolor=PLACEMENT, linestyle='--', linewidth=1.05)
    context.add_patch(Rectangle((-extent_x, -extent_y), 2*extent_x, 2*extent_y, facecolor='none',
                                edgecolor=VIEW, linewidth=.9, linestyle=':'))
    context.set_title(name, loc='center', color=INK, pad=2, fontweight='bold', fontsize=13)
    context.text(.5, -.025, f'{n:,} birds  ·  side {side} cells\n{temperature:g} °C  ·  {speed:g} m/s from {bearing:g}°',
                 transform=context.transAxes, ha='center', va='top', fontsize=9, color=INK, linespacing=1.5)

    for col, ((metrics, dots), ax) in enumerate(zip(frames, axes[1:])):
        setup_axis(ax, detail)
        if not margin:
            draw_polygon(ax, radius, facecolor=WALL_ZONE, edgecolor='none')
            draw_polygon(ax, radius - 2, facecolor='white', edgecolor='none')
            draw_wall(ax, radius)
        else:
            draw_polygon(ax, placement_radius, facecolor='#f6faf8', edgecolor=PLACEMENT, linestyle='--', linewidth=1.05)
            draw_wall(ax, radius)
        for key in (False, True):
            group = dots[key]
            if group:
                xs, ys = zip(*group)
                area = 16 if not margin else 2.65
                ax.scatter(xs, ys, s=area, c=DENSE if key else LIGHT, marker='o', linewidths=0,
                           alpha=1 if key else .87, zorder=3)
        scalebar(ax, detail, 2 if not margin else 10)
        ax.set_title('Placement  ·  0 min' if not col else 'Final positions  ·  120 min',
                     fontsize=13, color=INK, fontweight='bold', pad=9)
        ax.text(.5, -.055, f"Outer two wall rings  {metrics['edge_birds']:,}/{n:,}   ·   Dense birds  {metrics['dense_fraction']:.1%}",
                transform=ax.transAxes, ha='center', va='top', fontsize=9.6, color=INK)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('old', type=Path)
    parser.add_argument('padded', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    plt.rcParams.update({'font.family': 'DejaVu Sans', 'figure.facecolor': 'white', 'savefig.facecolor': 'white'})
    fig = plt.figure(figsize=(14, 9.4))
    grid = fig.add_gridspec(2, 3, width_ratios=(.55, 1, 1), left=.055, right=.97,
                            top=.84, bottom=.15, wspace=.12, hspace=.51)
    fig.text(.055, .96, 'Penguin locations over two simulated hours', fontsize=22,
             va='top', fontweight='bold', color=INK)
    fig.text(.055, .906, 'Seed 42 in each run. Each dot is one penguin; “dense” means at least three occupied neighboring cells.',
             fontsize=11.2, color=INK)
    draw_row([fig.add_subplot(grid[0, col]) for col in range(3)], 'Original map', args.old, 16, 0)
    draw_row([fig.add_subplot(grid[1, col]) for col in range(3)], 'Padded map', args.padded, 211, 121)
    handles = [
        Line2D([], [], lw=0, marker='o', color=LIGHT, label='0–2 neighbors'),
        Line2D([], [], lw=0, marker='o', color=DENSE, label='3–6 neighbors'),
        Line2D([], [], color=WALL, label='Map wall'),
        Line2D([], [], color=PLACEMENT, linestyle='--', label='Initial placement area'),
        Line2D([], [], color=VIEW, linestyle=':', label='Map area shown'),
    ]
    fig.legend(handles=handles, loc='lower center', bbox_to_anchor=(.5, .055), ncol=5, frameon=False, fontsize=10)
    fig.text(.055, .032, 'East is right, north is up. Scale is constant within each row. Wind bearings specify where the wind comes from.',
             color=INK, fontsize=9)
    fig.savefig(args.output, dpi=185, bbox_inches=None)
    plt.close(fig)


if __name__ == '__main__':
    main()
