# PengSim

PengSim is a .NET 10 terminal application for exploring a penguin simulation on a **hexagonal map**. The main menu offers three ways to start a run:

- **[1] Simulation from parameters** asks for each value in turn, pre-filled with the demo values: the three side lengths A, B and C, the population, the number of steps, wind direction, wind speed and temperature. Every prompt shows its allowed range and repeats until the value fits. The placement seed is not asked for; the UI picks it at random.
- **[2] Simulation from code** decodes a parameter code. If the code is malformed or describes invalid parameters, the prompt stays open and shows the reason.
- **[3] Demo simulation** places 500 penguins on a hex with 125-cell sides (46,501 cells) and calculates 1,000 iterations, retaining 1,001 frames (about 2 MB of coordinate data, plus runtime overhead).

Escape in a prompt returns to the menu.

Press **Enter** to calculate all steps at once, or **P** to calculate them one at a time with a progress bar. When generation finishes, review the elapsed time, speed, and simulation details, then press **Enter** to analyze the run from its starting positions.

Every run has a **parameter code**. It is shown in the analysis header next to the run's name and printed to the terminal when the app exits. Paste it into **[2]** to recreate the run. Thermal codes include the four behavioral settings. The center-approaching demo follows its original rule.

## Simulation flow

![Simulation flow showing parallel planning and sequential movement between freezing the state and logging the iteration.](src/Doc/simulation-flow.svg)

In the center demo, each penguin ranks its six neighbors and its own cell. Missing neighbors occupy empty slots at the end of the list. A penguin keeps its current cell until its turn, so staying put is always possible. The preference lists expire after each iteration.

## Run

Install the .NET 10 SDK, then run in an ANSI-capable terminal:

```bash
dotnet run --project src/PengSim.UI
```

If input or output is redirected, the menu is skipped and the demo prints one plain-text overview and exits.

### Watch the thermal penguins

The larger incubation case starts 3,160 penguins in a side-90 hexagon on a side-211 map and runs for two simulated hours. The population ceiling and weather come from Ancel et al. (2015). The placement, empty buffer and five-minute forecast are experimental choices. [Ancel et al., Animal Behaviour](https://doi.org/10.1016/j.anbehav.2015.09.019)

```powershell
dotnet run -c Release --project src/PengSim.UI -- --thermal --ancel-2008
```

For the matched hard-wall version, add `--side 90 --margin 0`. Both versions start with identical relative positions for each penguin when given the same seed. To save nine snapshots, add `--headless --csv --log-interval 15`.

The original small run uses this command.

```powershell
dotnet run -c Release --project src/PengSim.UI -- --thermal --seed 42 --steps 120 --horizon 5
```

In the viewer, the light-green **1** follows penguin 1 in both map panels. Use the right arrow to step one minute, **1–9** to play, **0** to pause, **+** to zoom, and **Q** to exit. To record the actual path and body balance per minute, run:

```powershell
dotnet run -c Release --project src/PengSim.UI -- --thermal --seed 42 --steps 120 --horizon 5 --headless --csv
$log = Get-ChildItem logs/csv/*.csv | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Import-Csv $log.FullName | Where-Object peng_id -eq '1' | Format-Table step,peng_pos_q,peng_pos_r,rule,neighbors,core_c,walk_j,spent_j
```

Rule **1** ranks sites by affordable survival over the forecast, proximity to the target core temperature and then total energy. Rule **2** chooses the nearest free direction to a blocked ideal. Rule **3** follows the most populated of six sectors within `--radius` (default 30 hexes) when local conditions are equal before walking costs. Rule **4** explores for `--random-steps` moves after `--stagnation` consecutive poor, stationary minutes in unchanged weather and neighbor layout (defaults 1 and 5). A poor site leaves an unmet regulation demand or exposes an isolated bird outside −10 to +20 °C. These behavioral settings are experiment assumptions. A burst takes precedence when triggered.

Each minute starts with the run's seeded movement order. Birds see the current occupancy when choosing. The final sites determine the actual energy, mass and core updates for that minute. A forecast of five minutes charges movement once, then projects four stationary minutes at fixed local conditions. Only the executed minute is booked. The colony starts at 30 kg, 36.9 °C and 60 MJ per bird. The thermal run uses the document's linear neighbor warming and direct upwind shelter variant, with zero solar input.

The CSV separates forecast energy (`forecast_spent_j`, over the planning horizon) from actual energy (`spent_j`, one minute including `walk_j`). `protection_w` is the reduction in positive dry heat loss at reference core versus a bird of the same mass in the open. Frame 0 is placement, with no energy spent or rule executed. See `--help` for the weather and behavior options.

### Run the experimental live viewer

From the repository root, use Python 3 and the .NET 10 SDK to build the shelter-search variant into a fresh output directory. In this variant, a penguin may look for a group when it has up to two immediate neighbors or when all nearby sites have equal conditions. The search requires a sheltered-site forecast, including the cost of one step, to rank above staying.

```powershell
python src/Doc/v1-diagnosis/sensitivity/build_preview.py --repo . --output logs/live-build --live
dotnet logs/live-build/viewer/PengSim.UI.dll --thermal --ancel-2008 --seed 103
```

Open the second command in an interactive terminal. The viewer starts playing immediately and calculates new minutes as it runs. When the first penguin exhausts its reserve, the viewer starts a new run with the same seed. Press **0** to pause, **1–9** to resume at the selected speed, or **Q** to quit.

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
- [AI design log](src/Doc/ai_doc.md) — change history and design decisions
- [How rendering works](src/PengSim.UI/RENDERING.md) — short technical overview

## Simulation storage and limits

A run is described by `ISimulationParameters`: three hexagon side lengths A, B and C, the penguin population, distribution, kind and seed, the number of steps, wind and temperature. `IHexMap` holds the map built from the sides and does all hex geometry: the inside check, neighbors, distances, the center cell, and random cells. `ISimulationParametersCodec` turns parameters into a short code and back. The code is hex numbers separated by `y`, with floats stored by their raw bits, so decoding gives back exactly the same values.

Positions use axial hex coordinates with the origin (0, 0) at the hexagon's bottom-left corner. **R** is the row, counted upward from the bottom side. **Q** is the top-left-to-bottom-right diagonal, counted to the right from the lower-left side. Neighbors differ by (±1, 0), (0, ±1) or ±(1, 1). A cell is on the map when 0 ≤ R ≤ B + C − 2, 0 ≤ Q ≤ A + C − 2, and −(A − 1) ≤ R − Q ≤ B − 1, so coordinates are never negative.

A run supports up to **65,535 penguins** (`ISimulationEngine.MaxPenguins`). The largest coordinate, A + C − 2 for Q and B + C − 2 for R, may be at most **65,535** (`MaxCoordinate`). Penguin IDs are consecutive `ushort` values starting at 1. Occupancy queries (`engine.Iterations[iteration][position]`) return the penguin ID on a cell, or `null` for an empty cell.

Each iteration stores an array of `PenguinPosition` values in ID order. To read a penguin’s position, use `engine.Iterations[iteration].Positions[id - 1]`. Each entry contains two 16-bit coordinates (4 bytes). For 1,000 penguins and 1,000 steps, the coordinate payload of the 1,001 snapshots is 4,004,000 bytes, plus collection overhead. Board area does not affect this payload.

When a simulation is created, the engine places the population itself. It draws random cells from `new Random(seed)`, keeps the ones inside the hexagon that are still empty, and repeats until everyone is placed. The same parameters therefore always give the same frame zero. Each step writes a fresh position array, so earlier frames remain available for read-only playback. A single occupied-position set serves collision checks as the demo resolves moves toward the center in the seeded shuffle order.
