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

**Notation.**

- Hyperparameters: neighbor weight $X$, wind weight $Y$, sight range $s$, forecast steps $T$.
- $D = \min(s, 5)$ is the number of scored rings.
- $p$ is the penguin's cell and $H$ its wellbeing.
- $R_d(c)$ is the ring of $6d$ slots at distance $d$ around cell $c$. Slots off the map count as empty.
- $f_d(c)$ is the slot $d$ steps upwind of $c$. $l_d(c)$ and $r_d(c)$ are its two neighbors on the same ring. Their weights are $\omega_f = 1$ and $\omega_l = \omega_r = \tfrac14$.
- $o_p(n) = 1$ if another penguin stands on $n$ within distance $s$ of $p$, and $0$ otherwise.
- $[\cdot]$ is 1 when its condition holds and 0 otherwise.

**Field score.** This is the shelter of cell $c$ as the penguin at $p$ sees it. An occupied slot earns $+X/d$ and an empty one costs $-XK/d$. The upwind slots add the same with $Y$ and $W$:

$$
F_p(c) = \sum_{d=1}^{D} \frac{1}{d}\left[\sum_{n \in R_d(c)} \Big(X\,o_p(n) - XK\,\big(1 - o_p(n)\big)\Big) + [W>0]\sum_{u \in \{f,l,r\}} \omega_u \Big(Y\,o_p(u_d) - YW\,\big(1 - o_p(u_d)\big)\Big)\right]
$$

**Wellbeing.** It starts at zero and adds the score of the cell occupied after each move. The logs record $F$ as `field_score` and $H$ as `wellbeing`.

$$
H_0 = 0, \qquad H_{t+1} = H_t + F_{p_{t+1}}(p_{t+1})
$$

**Forecast.** A score $v$ *sustains* the penguin if staying $T$ steps on such a field keeps its wellbeing positive:

$$
\mathrm{ok}(v) \iff H + T\,v > 0
$$

Let $N$ be the free neighbors of $p$, in the penguin's seeded direction order, which is reshuffled every step. The penguin checks the stages in order. Each stage returns a list of preferred cells, and every list ends with $p$.

**1 · Local.** The penguin stays if $\mathrm{ok}(F_p(p))$ holds or $N = \varnothing$. Otherwise, if

$$
N^{+} = \{\, n \in N : \mathrm{ok}(F_p(n)) \,\}
$$

is not empty, the list is $N^{+}$ sorted by $F_p(n)$ in descending order.

**Edge step**, used by stages 2 and 3. The penguin is in a crowd if at least 8 other penguins stand within $\min(2, s)$ steps. Let $C$ be the occupied neighbors of $p$ that touch another penguin besides $p$. With $\Delta = n - p$, the downwind progress of a step is

$$
\pi(n) = -\left[\Delta_Q \sin\theta + \Delta_R\left(\tfrac{\sqrt3}{2}\cos\theta - \tfrac12\sin\theta\right)\right]
$$

If $W > 0$ and the penguin is in a crowd, the edge step is

$$
e = \arg\max \{\, \pi(n) : n \in N,\ \pi(n) > 0,\ \exists\, m \in C : \operatorname{dist}(n, m) = 1 \,\}
$$

Otherwise there is no edge step.

**2 · Shelter.** This stage applies only if $X > 0$, or if $Y > 0$ and $W > 0$. The penguin is *gathering* ($g$) when it has no edge step.

The targets are the free cells $c$ with $\operatorname{dist}(p, c) \le s$ next to a penguin within sight of $p$. That penguin must have a neighbor within sight of $p$ unless $g$ holds.

Each target is scored with all penguins counted, $F_\varnothing$, minus the contribution of $p$, since $p$ leaves its cell. Here $d_c = \operatorname{dist}(p, c)$, and $\omega_p$ is $p$'s upwind weight on ring $d_c$ of $c$, or 0 if $p$ is not an upwind slot of $c$:

$$
\tilde F(c) = F_\varnothing(c) - [d_c \le D]\,\frac{1}{d_c}\Big(X(1+K) + [W>0]\,\omega_p\,Y(1+W)\Big)
$$

Leeward cells get a bonus when more penguins stand upwind than downwind of them. With $\mathrm{cov}_d(c) = o(f_d) + \tfrac14\big(o(l_d) + o(r_d)\big)$, measured upwind (↑) and downwind (↓):

$$
L(c) = [W>0]\; Y \max\!\left(0,\ \sum_{d=1}^{D} \frac{\mathrm{cov}^{\uparrow}_d(c) - \mathrm{cov}^{\downarrow}_d(c)}{d}\right)
$$

A target is eligible if $\tilde F(c) > F_p(p)$ and, unless $g$ holds, $\mathrm{ok}(\tilde F(c))$. The chosen target $c^\ast$ minimizes this tuple in lexicographic order:

$$
\Big(\, [\neg\,\mathrm{ok}(\tilde F(c))],\ -\big(\tilde F(c) + L(c)\big),\ \operatorname{dist}(p, c),\ c_Q,\ c_R \,\Big)
$$

The penguin steps to the free neighbor $n \in N$ with the smallest Euclidean distance $\lVert n - c^\ast \rVert$, so the list is $[n, p]$.

**3 · Edge following.** If an edge step $e$ exists, the list is $[e, p]$.

**4 · Exploring.** Otherwise, the list is $N$ in seeded order, followed by $p$.

![Parameter und Entscheidungslogik des Wohlbefindens](src/Doc/wohlbefinden.png)
