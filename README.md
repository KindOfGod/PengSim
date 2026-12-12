# PengSim

PengSim is a .NET 10 terminal application for exploring a penguin simulation on a **hexagonal map**. The main menu offers three ways to start a run:

- **[1] Simulation from parameters** asks for each value in turn, pre-filled with the demo values: the three side lengths A, B and C, the population, the number of steps, wind direction, wind speed and temperature. Every prompt shows its allowed range and repeats until the value fits. The placement seed is not asked for; the UI picks it at random.
- **[2] Simulation from code** decodes a parameter code. If the code is malformed or describes invalid parameters, the prompt stays open and shows the reason.
- **[3] Demo simulation** places 500 penguins on a hex with 100-cell sides (29,701 cells), scatters them across a central hex with 50-cell sides and calculates 1,000 iterations, retaining 1,001 frames (about 2 MB of coordinate data, plus runtime overhead).

Escape in a prompt returns to the menu.

Press **Enter** to calculate all steps at once, or **P** to calculate them one at a time with a progress bar. When generation finishes, review the elapsed time, speed, and simulation details, then press **Enter** to analyze the run from its starting positions.

Every run has a **parameter code**. It is shown in the analysis header next to the run's name and printed to the terminal when the app exits. Paste it into **[2]** to recreate the same run, including the seeded penguin placement.

### Try the minimal huddle rule

Choose **[3] Demo simulation** or select **11 DenseEdgeHuddle** under **[1] Simulation from parameters**. Then enter the four hyperparameters separated by spaces: neighbor weight, wind weight, sight range (in hexes) and forecast steps. Press Enter to keep **2 1 15 4** for DenseEdgeHuddle. Each one is a whole number up to 65535. Both weights can be zero. Sight range and forecast steps start at one.

A bird starts with wellbeing zero. After each move it adds the signed score of its actual field. A filled ring position at distance d contributes +neighbor weight/d and a missing one −neighbor weight/d. In wind the upwind position also contributes ±wind weight/d. The first five rings within sight count. An exposed edge gives the same penalty as empty ground. Wind speed above zero activates the wind term.

Each bird first checks staying and then its free neighbors. A local field qualifies if the forecast wellbeing + forecast steps × field score is strictly positive. It stays if possible, otherwise it takes the highest-scoring qualifying neighbor. If none qualifies it searches for free fields adjacent to a visible group of at least two neighboring other birds. It considers paths up to the sight range, preferring the nearest qualifying group field and otherwise the nearest group field strictly better than its best local option. The first step may be colder. With no reachable improvement it explores a random free direction. An entirely blocked bird stays. CSV and Parquet state columns expose wellbeing, actual field score and the planned stage.

Use **[2] Simulation from code** with `AyAyAy50y0y3z2z1zAz4y2Ay64y0z2328y0z1F4y0zn7D0` for 80 birds on a map with side lengths of 10, seed 42 and 100 steps. This kind 3 baseline selects a fresh group destination each turn. To try the persistent target with 500 birds, use `18y18y18y1F4y0y4z2z1zAz4y2Ay64y0z2328y0z1F4y0zn7D0`. Kind 4 keeps a reachable group destination while it improves on the current cell and local shelter is insufficient. Kind 5 evaluates the same visible group-edge fields and keeps a promising destination. It picks the best field before considering the immediate free steps, then takes the step ending closest to its destination. Use the same code with penguin kind 5 for a direct comparison. Kind 6 evaluates visible group-edge fields afresh each turn. Try the 100-cell sides, a centered 50-cell-side starting area, 500 birds and 10,000 steps using `64y64y64y1F4y2y6z2z1zAz4y2Ay2710y0z2328y0z1F4y0zn7D0`. Kind 8 evaluates up to five shelter rings around each visible target and favors a distant position when its field score is higher. Use the same code with penguin kind 8. Kind 9 gives better group-edge fields a leeward bonus when the weighted shelter upwind exceeds the occupancy downwind. Try it with sight range 15 using `64y64y64y1F4y2y9z2z1zFz4y2Ay2710y0z2328y0z1F4y0zn7D0`. Kind 10 requires strictly positive predicted wellbeing at a visible target. Otherwise it takes a free downwind step along the same group edge, then falls back to a random step if needed. The 10,000-step example uses wind from the south and code `64y64y64y1F4y2yAz2z1zFz4y2Ay2710y0z4650y0z1F4y0zn7D0`. Kind 11 allows incremental gathering and requires at least eight birds within two hex steps before following the edge. For the new variant use the same south-wind code with kind B. Kind 2 replays the earlier three-parameter rule.

![Parameter und Entscheidungslogik des Wohlbefindens](src/Doc/wohlbefinden.png)

## Simulation flow

![Simulation flow showing parallel planning and sequential movement between freezing the state and logging the iteration.](src/Doc/simulation-flow.svg)

Each penguin ranks its six neighbors and its own cell. Missing neighbors occupy empty slots at the end of the list. A penguin keeps its current cell until its turn, so staying put is always possible. The preference lists expire after each iteration.

## Run

Install the .NET 10 SDK, then run in an ANSI-capable terminal:

```bash
dotnet run --project src/PengSim.UI
```

If input or output is redirected, the menu is skipped and the demo prints one plain-text overview and exits.

## Command line

`src/PengSim.CLI` runs one logged simulation without the terminal UI, for logging and tuning. `--log` and `--log-interval` are required. Then give either a parameter code or every parameter:

```bash
dotnet run --project src/PengSim.CLI -c Release -- --log parquet --log-interval 10 --code <code>
dotnet run --project src/PengSim.CLI -c Release -- --log csv --log-interval 1 \
  --side-a 100 --side-b 100 --side-c 100 --penguins 500 --distribution centereduniform \
  --kind denseedgehuddle --steps 10000 --wind-direction constant:180 --wind-speed constant:5 \
  --temperature constant:-20

# Hyperparameter search: keep one code and change only the values after the kind.
dotnet run --project src/PengSim.CLI -c Release -- --log parquet --log-interval 10 --code <code> \
  --kind denseedgehuddle,12,3,41
```

Hyperparameters follow the kind, separated by commas, in the order neighbor weight, wind weight, sight range and forecast steps. Values you leave off keep the kind's defaults, or the code's values with `--code`. With `--code`, `--kind` must name the code's kind. The run prints its parameter code and writes `replay.txt`, `environment.<format>` and `penguins.<format>` to a new folder `logs/<format>/run_<time>/`. Run with `--help` for all options.

## Edit a code

`src/PengSim.Web` is a small local page for changing single parameters of a code:

```bash
dotnet run --project src/PengSim.Web
```

Open http://localhost:5080, paste a code, and click **Load**. Every parameter appears as a field. Any change is encoded right away, and the new code highlights the segments that changed. Changing the kind resets its hyperparameters to the new kind's defaults. `http://localhost:5080/?code=<code>` opens a code directly. Copy the new code into the UI or the CLI with `--code`.

## Measure render times

```bash
PENGSIM_PROFILE=1 dotnet run --project src/PengSim.UI
```

Start a simulation from the menu, press **Enter** at the completion screen to analyze it, then navigate or play back frames. Press **Q** to write `pengsim-profile.log` in the working directory. The report includes the rendered frame count, initial heatmap build time, average frame preparation time, and average and slowest output updates. Set `PENGSIM_PROFILE_PATH` to choose another file. Redirected runs profile one overview frame.

## Visualization

The **main map** shows the area you are looking at. The **minimap** shows the whole world, with yellow hexes outlining your current view.

- **Zoom out (`-`):** Nearby hexes are grouped into larger hexagonal areas. Their color shows how many penguins are in each area.
- **Zoom in (`+`):** Each area becomes smaller, revealing more detail. At **L0**, each hex represents one actual map cell.
- **Colors:** Blue indicates fewer penguins; purple and red indicate higher density. Hollow hexes are empty.
- **Map edges:** Teal dots mark the boundary of the hexagonal world. The viewing window is rectangular, so it can also show empty space outside the world.

| Key | Action |
| --- | --- |
| `+` / `-` | Zoom in / out |
| WASD | Move the view while zoomed in |
| Shift + WASD | Move one cell at a time |
| Backspace | Pause and jump to the initial frame |
| Left / right arrow | Pause and step back / forward one frame |
| `1`–`9` / `0` | Play at the selected frames per second / pause |
| `R` | Reset view |
| `Q` | Quit |

## Project structure

- `src/PengSim.BL/` — simulation logic
- `src/PengSim.UI/` — terminal visualization and demo
- `src/PengSim.CLI/` — command line for logged runs
- `src/PengSim.Web/` — local page for editing parameter codes
- `src/PengSim.BL.Tests/`, `src/PengSim.CLI.Tests/`, `src/PengSim.Web.Tests/` — tests
- [AI design log](src/Doc/ai_doc.md) — change history and design decisions
- [How rendering works](src/PengSim.UI/RENDERING.md) — short technical overview

## Simulation storage and limits

A run is described by `ISimulationParameters`: three hexagon side lengths A, B and C, the penguin population, distribution, kind and seed, the number of steps, wind and temperature. `IHexMap` holds the map built from the sides and does all hex geometry: the inside check, neighbors, distances, the center cell, and random cells. `ISimulationParametersCodec` turns parameters into a short code and back. The code is hex numbers separated by `y`, with floats stored by their raw bits, so decoding gives back exactly the same values.

Positions use axial hex coordinates with the origin (0, 0) at the hexagon's bottom-left corner. **R** is the row, counted upward from the bottom side. **Q** is the top-left-to-bottom-right diagonal, counted to the right from the lower-left side. Neighbors differ by (±1, 0), (0, ±1) or ±(1, 1). A cell is on the map when 0 ≤ R ≤ B + C − 2, 0 ≤ Q ≤ A + C − 2, and −(A − 1) ≤ R − Q ≤ B − 1, so coordinates are never negative.

A run supports up to **65,535 penguins** (`ISimulationEngine.MaxPenguins`). The largest coordinate, A + C − 2 for Q and B + C − 2 for R, may be at most **65,535** (`MaxCoordinate`). Penguin IDs are consecutive `ushort` values starting at 1. Occupancy queries (`engine.Iterations[iteration][position]`) return the penguin ID on a cell, or `null` for an empty cell.

Each iteration stores an array of `PenguinPosition` values in ID order. To read a penguin’s position, use `engine.Iterations[iteration].Positions[id - 1]`. Each entry contains two 16-bit coordinates (4 bytes). For 1,000 penguins and 1,000 steps, the coordinate payload of the 1,001 snapshots is 4,004,000 bytes, plus collection overhead. Board area does not affect this payload.

When a simulation is created, the engine places the population itself. It draws random cells from `new Random(seed)`, keeps the ones inside the hexagon that are still empty, and repeats until everyone is placed. The same parameters therefore always give the same frame zero. Each step writes a fresh position array, so earlier frames remain available for read-only playback. A single occupied-position set serves collision checks as the demo resolves moves toward the center in the seeded shuffle order.
