# PengSim

PengSim simulates penguins huddling on a hexagonal map in wind and cold. It is a .NET 10 solution with a terminal UI, a command line for logged runs, and a small web page for editing parameter codes.

## Use

Install the .NET 10 SDK and run every command from the repository root.

### Terminal UI

```bash
dotnet run --project src/PengSim.UI
```

The main menu offers three ways to start a run:

- **[1] Simulation from parameters** asks for each value in turn: the side lengths A, B and C, the population, the start distribution, the penguin kind and its hyperparameters, the number of steps, the weather, and the logging. The UI picks the seed at random.
- **[2] Simulation from code** replays a parameter code and asks only about logging.
- **[3] Demo simulation** runs 500 final penguins on a hexagon with 100-cell sides for 1,000 steps, with the wind coming from the south.

Press **Esc** in a prompt to return to the menu. After the form, press **Enter** to calculate all steps at once or **P** to step through them with a progress bar. Then press **Enter** to view the run. The parameter code appears in the header and is printed when the app exits.

| Key | Action |
| --- | --- |
| `+` / `-` | Zoom in / out (at L0, one hex is one cell) |
| WASD, Shift + WASD | Move the view, or move it one cell at a time |
| Left / right arrow, Backspace | Step one frame back / forward, or jump to frame 0 |
| `1`–`9` / `0` | Play at 1–9 frames per second / pause |
| `R` / `Q` | Reset the view / quit |

The colors show penguin density: blue for few, purple and red for many, and hollow hexes for empty cells. The minimap marks your current view in yellow.

### Command line

```bash
dotnet run --project src/PengSim.CLI -c Release -- --log parquet --log-interval 10 --code <code>
dotnet run --project src/PengSim.CLI -c Release -- --log csv --log-interval 1 \
  --side-a 100 --side-b 100 --side-c 100 --penguins 500 --distribution centereduniform \
  --kind final,2,1,15,4 --steps 10000 --wind-direction constant:180 \
  --wind-speed constant:1 --temperature constant:1
```

Run with `--help` to list every option and the weather functions: `constant`, `linear`, `sine` and `step`. The CLI also accepts `--code` together with `--kind final,<values>`, which replaces only the hyperparameters, so you can search over them from one code.

### Parameter code editor

```bash
dotnet run --project src/PengSim.Web   # then open http://localhost:5080
```

Paste a code and click **Load**, then edit any field. The page shows the new code right away.

### Logs

When logging is on, each run writes a new folder `logs/<csv|parquet>/run_<time>/`, created inside the working directory. Step 0, every n-th step, and the last step are logged.

| File | Columns |
| --- | --- |
| `replay.txt` | The code, kind, hyperparameters, seed, steps, log interval, map, population and distribution |
| `environment.*` | `step`, `env_wind_strength` (0–2), `env_wind_dir` (degrees in [0, 360)), `env_cold_strength` (0–2) |
| `penguins.*` | `step`, `peng_id`, `peng_pos_r`, `peng_pos_q`, plus `wellbeing`, `acc_field_score`, `field_score` and `planning_stage` (0 Stay, 1 Local, 2 Shelter, 3 EdgeFollowing, 4 Exploring) for final penguins |

### Tests and profiling

```bash
dotnet test src/PengSim.slnx
PENGSIM_PROFILE=1 dotnet run --project src/PengSim.UI   # press Q to write pengsim-profile.log
```

Set `PENGSIM_PROFILE_PATH` to write the profile to another file.

## How it works

**Map.** The map is a hexagon with side lengths A, B and C, in axial coordinates (Q, R) with the origin at the bottom-left corner. A run holds up to 65,535 penguins, and each cell holds at most one.

**Parameters.** Every run is fully described by its parameter code, which includes the seed. The seed drives placement, the move order, and each penguin's direction order, so the same code always replays the same run.

**Weather.** In each step, the wind direction θ (the bearing the wind comes from: 0° is north, clockwise), the wind factor W, and the cold factor K are evaluated from their functions. W and K range from 0 to 2, with 1 as normal, and are rounded to hundredths.

**A step.**

1. Every penguin plans against the same frozen positions, in parallel, and produces a ranked list of preferred cells that always ends with its own cell.
2. The penguins move one at a time in a random order. Each takes the first cell on its list that is still free.
3. Each final penguin lets its wellbeing fade and adds the score of its new cell.

![Simulation flow](src/Doc/simulation-flow.svg)

There are two penguin kinds:

- **0 CenterApproaching** is a demo rule. It steps toward the map center.
- **1 Final** is the wellbeing rule described below.

## Final penguin equations

The hyperparameters are the neighbor weight $X$, the wind weight $Y$, the sight range $Z$, and the forecast $H$ in steps. The environment factors are wind $W$ and cold $K$, each from 0 to 2, where 1 is normal.

**Field score.** The score of a cell sums the five rings around it, whatever the sight range:

$$
F = \sum_{d=1}^{5} \frac{X \cdot N_d + Y \cdot U_d}{(X+Y)\, d^2}
$$

- **Neighbors.** Ring $d$ has $6d$ slots, $B_d$ of them occupied. Each occupied slot earns 1, each empty slot costs $K$: $N_d = B_d - K\,(6d - B_d)$.
- **Wind.** Only the three upwind slots of the ring count: the slot straight upwind with weight 1 and its two flanks with ¼ each, $\frac32$ in total. With $S_d$ the weight of the occupied ones, $U_d = S_d - W\,(\frac32 - S_d)$. In calm weather $U_d = 0$.

Slots off the map count as empty. When a penguin rates another cell, its own cell counts as empty. The weights only set a ratio: $(2,1)$ and $(4,2)$ both give neighbors $2/3$ and wind $1/3$. When both are zero, every score is zero.

**Wellbeing.** Older scores fade with a half-life of five steps. After each step the penguin adds the score of the cell it now stands on:

$$
WB_0 = 0, \qquad WB_{t+1} = 0.5^{1/5}\, WB_t + F
$$

A cell **keeps the penguin warm** if $0.5^{1/5}\, WB_t + H \cdot F > 0$. The log also holds `acc_field_score`, the plain sum of all scores.

**Crowd.** A penguin stands in a crowd when at least 8 of the 18 cells within two steps are occupied.

**The movement rules**, checked in this order:

0. **Stay.** If its own cell keeps it warm or no neighbor is free, it stays.
1. **Check locally.** If a free neighbor keeps it warm, it moves to the best one.
2. **Look for a better cell within sight.** It rates the free cells next to penguins within $Z$ steps that it can reach over free cells, and takes one step toward the best one. In a crowd only cells that keep it warm count; otherwise all of them do.
3. **Follow the huddle edge.** In a crowd it steps downwind, straight downwind first. Without wind it stays.
4. **Explore at random.** Otherwise it tries every neighbor in a random order.
