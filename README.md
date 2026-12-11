# PengSim

PengSim is a .NET 10 terminal application for exploring a penguin simulation on a **hexagonal map**. The main menu offers three ways to start a run:

- **[1] Simulation from parameters** asks for each value in turn, pre-filled with the demo values: the three side lengths A, B and C, the population, the number of steps, wind direction, wind speed and temperature. Every prompt shows its allowed range and repeats until the value fits. The placement seed is not asked for; the UI picks it at random.
- **[2] Simulation from code** decodes a parameter code. If the code is malformed or describes invalid parameters, the prompt stays open and shows the reason.
- **[3] Demo simulation** places 500 penguins on a hex with 125-cell sides (46,501 cells) and calculates 1,000 iterations, retaining 1,001 frames (about 2 MB of coordinate data, plus runtime overhead).

Escape in a prompt returns to the menu.

Press **Enter** to calculate all steps at once, or **P** to calculate them one at a time with a progress bar. When generation finishes, review the elapsed time, speed, and simulation details, then press **Enter** to analyze the run from its starting positions.

Every run has a **parameter code**. It is shown in the analysis header next to the run's name and printed to the terminal when the app exits. Paste it into **[2]** to recreate the same run, including the seeded penguin placement.

## Try the FF1 model

Choose **[2] Simulation from code**, paste the following line, and select **0 None** for logging. Press **Enter** to run, then **Enter** to open playback.

```text
23y23y23y1F4y0y1y385y3E8y0z6978y0z76Cy0zn91AyZSEy0y0
```

This run starts 500 thermal penguins uniformly on a hexagon with 35 cells per side (seed 901). It simulates 1,000 minutes at −23.3 °C with a 19 m/s wind from the west. To compare priorities from exactly the same starting positions, change only `ZSE` to `ESZ` in the code.

To set up your own run, choose **[1] Simulation from parameters** and select penguin kind **1 Thermal**. The first applicable rule in the chosen order determines the action. **Z** explores after five stagnant minutes under adverse conditions, **S** heads toward a visible group when seeking shelter, and **E** compares nearby cells with staying for five minutes. If a preferred local move is blocked, E accepts only a destination with a better forecast than staying. If none is free, the penguin stays.

The wind options are **Direct**, **Linear** and **Quadratic**. Direct shelter needs an immediate upwind neighbor. The other options use the nearest upwind penguin up to four cells away. Huddle warming can rise linearly or quadratically with the share of occupied neighbors. The example uses direct wind shelter and linear warming.

## Simulation flow

![Simulation flow showing parallel planning and sequential movement between freezing the state and logging the iteration.](src/Doc/simulation-flow.svg)

Each penguin ranks its six neighbors and its own cell. Missing neighbors occupy empty slots at the end of the list. A penguin keeps its current cell until its turn, so staying put is always possible. The preference lists expire after each iteration.

## Run

Install the .NET 10 SDK, then run in an ANSI-capable terminal:

```bash
dotnet run --project src/PengSim.UI
```

If input or output is redirected, the menu is skipped and the demo prints one plain-text overview and exits.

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

A run is described by `ISimulationParameters`: the map dimensions, population, distribution, kind, seed, duration and weather. Thermal runs also specify rule order, wind shelter and huddle warming. `IHexMap` supplies the map geometry. `ISimulationParametersCodec` stores the parameters in fields separated by `y`. Thermal codes append the rule order and the two model choices.

Positions use axial hex coordinates with the origin (0, 0) at the hexagon's bottom-left corner. **R** is the row, counted upward from the bottom side. **Q** is the top-left-to-bottom-right diagonal, counted to the right from the lower-left side. Neighbors differ by (±1, 0), (0, ±1) or ±(1, 1). A cell is on the map when 0 ≤ R ≤ B + C − 2, 0 ≤ Q ≤ A + C − 2, and −(A − 1) ≤ R − Q ≤ B − 1, so coordinates are never negative.

A run supports up to **65,535 penguins** (`ISimulationEngine.MaxPenguins`). The largest coordinate, A + C − 2 for Q and B + C − 2 for R, may be at most **65,535** (`MaxCoordinate`). Penguin IDs are consecutive `ushort` values starting at 1. Occupancy queries (`engine.Iterations[iteration][position]`) return the penguin ID on a cell, or `null` for an empty cell.

Each iteration stores an array of `PenguinPosition` values in ID order. To read a penguin’s position, use `engine.Iterations[iteration].Positions[id - 1]`. Each entry contains two 16-bit coordinates (4 bytes). For 1,000 penguins and 1,000 steps, the coordinate payload of the 1,001 snapshots is 4,004,000 bytes, plus collection overhead. Board area does not affect this payload.

When a simulation is created, the engine places the population itself. It draws random cells from `new Random(seed)`, keeps the ones inside the hexagon that are still empty, and repeats until everyone is placed. The same parameters therefore always give the same frame zero. Each step writes a fresh position array, so earlier frames remain available for read-only playback. A single occupied-position set serves collision checks as the demo resolves moves toward the center in the seeded shuffle order.
