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
- **[3] Demo simulation** runs 500 huddle penguins on a hexagon with 100-cell sides for 1,000 steps, with the wind coming from the south.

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
  --kind huddle,2,1,15,4 --steps 10000 --wind-direction constant:180 \
  --wind-speed constant:1 --temperature constant:1
```

Run with `--help` to list every option and the weather functions: `constant`, `linear`, `sine` and `step`. The CLI also accepts `--code` together with `--kind huddle,<values>`, which replaces only the hyperparameters, so you can search over them from one code.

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
| `penguins.*` | `step`, `peng_id`, `peng_pos_r`, `peng_pos_q`, plus `wellbeing`, `field_score` and `planning_stage` (0 not planned yet, 1 Local, 2 Shelter, 3 EdgeFollowing, 4 Exploring) for huddle penguins |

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
3. Each huddle penguin adds the score of its new cell to its wellbeing.

![Simulation flow](src/Doc/simulation-flow.svg)

There are two penguin kinds:

- **0 CenterApproaching** is a demo rule. It steps toward the map center.
- **1 Huddle** is the wellbeing rule described below.

## Huddle penguin equations

The hyperparameters are the neighbor weight $X$, the wind weight $Y$, the sight range $Z$, and the forecast $H$ in steps. The environment factors are wind $W$ and cold $K$, each from 0 to 2, where 1 is normal.

**Field score.** For each ring $d$ around a cell, $B_d$ and $E_d$ count the occupied and empty slots, and $S_d$ and $U_d$ count the sheltered and open upwind slots. The upwind slots are the slot straight upwind, weighted 1, and its two flanks, weighted ¼ each. A slot off the map counts as empty.

$$
F = \sum_{d=1}^{5} \frac{X\times(B_d - K E_d) + [W>0]\; Y\times(S_d - W U_d)}{d^2 (X+Y)}
$$

The integer weights set the relative contribution of neighbors and wind. For example, $(2,1)$ and $(4,2)$ both give neighbors a share of $2/3$ and wind a share of $1/3$. The leeward shelter bonus uses the same wind share. When both weights are zero, the field score and the bonus are zero.

**Wellbeing.** It starts at zero and adds the score of the cell the penguin stands on after each step:

$$
WB_0 = 0, \qquad WB_{t+1} = WB_t + F
$$

**The four movement rules**, checked in this order:

1. **Check locally.** If $WB_t + H \cdot F > 0$, the penguin stays. Otherwise it moves to the free neighbor with the highest $F$ among those that pass the same test.
2. **Look for shelter within sight.** It picks a better free cell within $Z$ steps next to other penguins and takes one step toward it. Targets that pass the forecast test come first. Among those, the highest $F$ plus leeward shelter wins, then the shortest distance.
3. **Follow the huddle edge.** With wind and at least 8 penguins within two steps, it keeps contact with the same edge bird and takes the free step that moves furthest downwind: the largest $p(s) = \Delta r(s) \cdot \hat w > 0$.
4. **Explore at random.** Otherwise it takes the first free neighbor in a random order. If every neighbor is occupied, it stays.

![Parameter und Entscheidungslogik des Wohlbefindens](src/Doc/wellbeing.png)
