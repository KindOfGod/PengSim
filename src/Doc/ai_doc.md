# PengSim changes and design decisions

## 2026-11-22 — Initial .NET 10 scaffold

- `PengSim.UI` is the console entry point. It starts and exits without producing output.
- `PengSim.BL` is the class library for the simulation core. Simulation rules and state will be added once their behavior is defined.
- The console app references the class library so it can run the simulation when the core is implemented. The library has no dependency on the console app and can be used from other front ends or tested independently.
- Both projects target `net10.0` and are grouped in `PengSim.slnx` for a single solution build.
- `src/.gitignore` excludes `bin` and `obj` directories under `src`. Project files, source code, the solution, and this log belong in version control.

Add an entry here when making a change or deciding how the simulation is designed. Record what changed and why.

## 2026-11-22 — Simulation model and console demo

- `PengSim.BL.Contracts.ISimulationEngine` exposes simulation creation and the current simulation. The BL Autofac module shares one engine per container. Each successful creation returns a new simulation and makes it current.
- Each `Simulation` owns its grid and a dictionary keyed by penguin ID. IDs start at 1 in each simulation. The grid uses 0 for an empty cell, and `AddPenguin` updates both the grid and the dictionary. A cell can hold one penguin.
- The grid uses zero-based column and row coordinates. Odd columns are shifted down by half a cell to represent flat-topped hexagons.
- The console app builds the Autofac container and injects the engine and Spectre.Console interface into the demo. Demo penguins are placed by the UI, so the engine creates an empty simulation that other callers can populate.

## 2026-11-22 — Staggered grid display

- The demo uses pointy-topped hex coordinates with odd rows offset right by half a cell.
- Autofac injects the UI's `EnvironmentDrawer` into the demo. The drawer reads occupancy from the integer grid and renders hollow hexagons for empty cells and blue filled hexagons for penguins. A rounded Spectre.Console panel frames the board.

## 2026-11-22 — Zoomable console map

- The UI generates a repeatable 240 × 120 world with 5,000 penguins in five clusters. It keeps an occupied-position list for density rendering. The simulation still owns the full grid and penguin dictionary.
- The camera starts with the whole world visible and zooms around its center. The view switches to individual cells once the visible area fits at hex resolution. Both renderers use the world row parity for the horizontal offset.
- The heatmap buckets occupied positions inside the viewport. Fixed count thresholds determine the colors and glyphs so a color has the same meaning across successive views. Detailed rendering only reads visible cells. The simulation supports one penguin per cell.
- Spectre.Console Live refreshes on navigation or terminal resize. With redirected input or output, the app prints a single heatmap and exits.

## 2026-11-22 — Heatmap dots and scale

- The zoomed-out view uses dots colored by density, with a scale below the map showing penguin counts per bucket. The map and scale share one set of color thresholds. The detailed view uses blue filled hexagons for penguins.

## 2026-11-22 — Hierarchical hex heatmap

- Each heatmap level groups seven hexes from the preceding level into one parent. The parent contains a center cell and its six neighbors. The grouping is anchored to world coordinates, so panning preserves parent membership and counts.
- The drawer builds the levels once from the static grid and uses each parent's world bounds to select cells near the viewport. A parent at the edge can include penguins outside the viewport because its count covers the whole parent.
- A shared staggered-row renderer draws actual and aggregated hexes. The panel title shows L0 for actual cells and L1 or higher for parents. The heatmap scale counts penguins per parent hex.

## 2026-11-22 — Hexagonal playground and zoom limit

- The demo's playable footprint is a radius-80 hex centered in the grid. Placement and rendering use that same footprint. The parent lattice is anchored at the center. The full-world heatmap draws a regular hex that encloses all parents at the chosen resolution. Any extra edge cells represent empty padding.
- The first view that fits individual cells is the maximum interactive zoom. Zooming in from that L0 view stops, and zooming out and panning remain available.

## 2026-11-22 — Hexagonal camera and minimap

- The camera stores an axial center and hex radius. Each parent view projects the same hex-shaped selection through the aggregation hierarchy, then renders a regular hex around the projected center. Dim dots mark padding or cells outside the playable region.
- The minimap displays the full world and marks coarse hexes that contain cells from the camera region. On narrow terminals the panels stack. The marker changes at the minimap's displayed cell resolution.
- The heatmap precomputes counts per parent level. The main map and minimap share the renderer, and panning reuses the aggregated counts.

## 2026-11-22 — Compact map panels

- The terminal size determines how much detail fits. Each panel then sizes its border to the rendered hex and title, so the minimap stays one column away from the main panel even on wide terminals.

## 2026-11-22 — Minimap pan steps

- The viewport marker is a regular hex with a fixed radius at each zoom level. Pan keys move its center one minimap cell at a time and place the main camera at that parent cell's center in the base grid. Panning stops before the marker would cross the minimap boundary.

## 2026-11-22 — Clear the interactive terminal on startup

- The console clears once before starting the live map, so the first frame appears at the top. Redirected input or output still produces a single snapshot.

## 2026-11-22 — Global minimap navigation

- The minimap keeps the entire world visible and reserves space for the viewport marker to overlap the world outline. Pan keys can reach edge parents even when the center of an edge parent lies outside the playable area.
- Shift plus an arrow pans one base cell at a time so you can reach locations between minimap centers. On a terminal that can display only one overview cell, regular pan keys also use base-cell steps.

## 2026-11-22 — Precomputed map hierarchy

- Startup builds the full parent hierarchy, including density, base-cell membership, a bounds check, and a playable landing point for every parent. The full-world overview reuses the stored levels directly. Panning and zooming query the stored membership and counts.

## 2026-11-22 — Stable map layout and UI folders

- Both panels stay visible at every zoom level. The main panel uses the largest hex that fits the available rows and columns. Zooming switches between stored aggregation levels while the panel size stays fixed. A magenta ring distinguishes the map outline from grey off-map cells.
- The UI keeps coordinates, the camera, and aggregation in `Map`, terminal drawing in `Rendering`, and sample data in `Demo`. `Program` wires them together at the project root.

## 2026-11-22 — Shared overview resolution

- The minimap has more room, especially on wide terminals. Both panels use the finest full-world aggregation level that fits them. The minimap keeps that level while the main map zooms in.
- When space is tight, the viewport marker uses the room around the overview. The full-world heatmap and the marker's hex shape stay visible at the edges.

## 2026-11-22 — Compact minimap and Information panel

- The minimap border fits the projected bounds of the world and active viewport marker. This keeps the map compact and allows the marker to extend beyond the world at the edges.
- An empty Information panel fills the space below the minimap. The layout reserves at least one content row for it when selecting the shared overview resolution.

## 2026-11-22 — Consistent overview cells

- The main heatmap and minimap show empty cells within the full-world hex as hollow hexagons. The overview displays hollow and filled hexagons inside a purple outline. Grey off-map dots are used only when zoomed in.

## 2026-11-22 — Application frame and simulation details

- The console wraps the maps, Information panel, legend, and controls in a border titled “Penguine Simulation”. Two rows show the simulation name and output path with Spectre.Console's penguin and folder icons.
- The demo is named “Penguin colonies demo” and shows “Unsaved” until an output path is supplied. Rendering accepts an optional path and reserves space for the metadata in its terminal layout.

## 2026-11-22 — Iteration view and colors

- The heatmap, minimap, Information panel, and density legend sit inside a separate iteration frame. The demo displays iteration 0. The simulation metadata and keyboard shortcuts sit outside that frame, leaving room for playback controls when playback is implemented.
- Frame colors distinguish the application, iteration, main map, minimap, and Information panel. Heatmap density colors retain their existing meaning.

## 2026-11-22 — Restrained terminal palette

- Neutral borders group panels. Teal marks the app title, the active iteration frame, and the map outline.
- The density scale progresses from medium blue to pale ice blue as the population rises. Empty cells stay grey. The minimap viewport keeps its diamond glyph and uses a dark neutral background, leaving its density colors readable.

## 2026-11-22 — Warm density scale

- The heatmap and legend use pale yellow for low nonzero density, orange for middle ranges, and red for the highest density. Empty cells are neutral grey. Individual penguins at L0 remain blue.

## 2026-11-22 — Blue-to-red density scale

- The lowest nonzero density shares the single-penguin blue used at L0. The heatmap and legend progress through violet and rose to red at the highest density.

## 2026-11-22 — Finer density bands

- The heatmap has nine occupied density bands plus grey for empty cells. The first four bands distinguish small groups of one to seven penguins. The larger ranges extend to 128 or more so dense clusters remain distinguishable in the overview.
- Counts use the same scale across the heatmap, minimap, and legend. The compact legend gets its endpoints from the density bands.

## 2026-11-22 — Readability refactor

- The console session handles input and redraws. Separate rendering code composes the frames, draws the map panels, fits them to the terminal, and defines the palette.
- The hierarchy builder separates base-cell grouping, parent aggregation, and cached level data. XML summaries document the simulation and UI methods. The console output, navigation, demo data, and simulation behavior are preserved.

## 2026-11-22 — High-contrast minimap selection

- The viewport overlay uses dark diamonds on a teal background to distinguish the selected region from the density map. Its key uses the same styling.

## 2026-11-22 — Terminal rendering and demo placement (PRs #2–6)

- The UI draws directly into a terminal buffer. Each row carries its own ANSI styling so the presenter can update only changed rows. FrameLayout sizes the panels and selects the shared overview level. The README covers controls and the rendering guide explains the coordinate conversions.
- Display buckets use a world-aligned, power-of-two axial lattice. The heatmap scans occupied cells inside the playable hex and stores sparse counts at each coarser level. Both panels reuse those counts during navigation and resize. At L0 the main map reads the selected grid directly.
- The minimap projects the main panel’s rectangular bounds into overview coordinates. Its yellow outline keeps the same dimensions while panning at a fixed zoom, and teal dots mark the world edge.
- Demo placement shuffles playable cells and selects distinct positions so each penguin starts in an empty cell.

## 2026-11-22 — Simulation generation and playback (PR #7)

- The demo places 5,000 penguins on a radius-150 hex. HexCell now lives in the business layer so movement and rendering share axial coordinates and hex distance. Each step clones the previous occupancy grid and moves penguins in placement order. A penguin can enter an empty neighboring cell closer to the center. Squared physical distance breaks ties between inward paths. Placement closes after the first step.
- Generating 1,000 steps retains 1,001 grids in memory, including the starting positions. The interactive menu opens the demo with 2, shows generation progress and timing, and waits for A to analyze the run. Redirected input or output produces one plain-text overview of the initial frame.
- Analysis starts paused at frame zero. Left and right step through history, Home rewinds and pauses, 1–9 select frames per second, and 0 pauses. Playback stops at the final frame. Selecting a different iteration rebuilds the heatmap for its occupancy grid.

## 2026-11-23 — Interface-based simulation and UI

- ISimulationEngine returns ISimulation. Frames expose the read-only IEnvironment grid and the ID lookup exposes IPenguin. Grid writes and frame copying use the internal IMutableEnvironment contract so model code can advance the simulation while renderers can only read frames.
- The console entry point registers the demo, map, and rendering services with Autofac and resolves ISimulationDemo. Interface-returning factories create cameras and heatmaps for a footprint, buffers for a terminal size, and presenters for an interactive session. Coordinates, panel bounds, and pixels are value types.

## 2026-11-23 — Render timing

Run `PENGSIM_PROFILE=1 dotnet run --project src/PengSim.UI` to profile the analysis view. Each displayed map frame contributes one preparation sample (composing and encoding rows) and one output sample (presenting those rows). The initial heatmap build has its own timer. The report is written when the view exits, to `pengsim-profile.log` or the file named by `PENGSIM_PROFILE_PATH`. Simulation generation and later heatmap rebuilds are outside the frame timers.

## 2026-11-23 — Isolate the demo movement rule

IPenguin.Move delegates to the private MoveTowardCenterForDemo method. This identifies the inward step as a temporary demo rule and keeps it replaceable through the existing movement contract. The root AGENTS.md records the interface, member ordering, and documentation conventions.

## 2026-11-23 — One environment contract for playback

IEnvironment exposes dimensions and read-only occupancy. Simulation owns the row-major cell array. During placement the initial frame reflects added penguins. Each step clones the array once, applies the demo moves to that copy in placement order, and appends a read-only view of the completed grid. Earlier frames keep their own arrays. This removes the separate writable environment interface.

## Simulation access through the engine

ISimulationEngine is the public entry point for creation, placement, stepping, and playback history. The demo requests each step through the engine and passes its read-only Iterations list to the viewer. Index zero reflects placement until the first step. Each subsequent index holds a completed grid. Creating a new run starts a separate history. The mutable simulation is internal to the business layer.

## Demo generation and screen responsibilities

SimulationDemo coordinates the start menu, generation, and analysis. It places penguins and advances the engine, passing timing and population snapshots to IDemoScreen. DemoScreen owns menu shortcuts, progress formatting, and resize redraws. Redirected runs skip the menus and render the initial overview.

## Clear the terminal on quit

Quitting an interactive menu or playback clears the visible display and returns the cursor to the top left for the shell prompt. TerminalPresenter performs this cleanup when its session ends.

## Playback rewind shortcut

Backspace replaces Home for pausing playback and returning to iteration zero. The camera keeps its current zoom and position.

## Playback shortcut colors

The playback footer uses the iteration border’s accent color for each key and the terminal’s default foreground for its action, making the shortcuts easier to scan.

## Restore population values in the heatmap legend

Each swatch shows the inclusive penguin count range for one displayed hex. Map colors and legend labels use the same thresholds. Narrow layouts reserve extra rows so the high-density ranges stay visible alongside the low-density ranges.

## Interface-only contracts

Contracts contains only interfaces. The Environment and Penguin implementations live in Model alongside Simulation, which constructs them. Consumers continue to access frames and penguins through IEnvironment and IPenguin.

## Position arrays and 16-bit simulation limits

The engine supports 1–65,000 columns, 1–65,000 rows and up to 65,000 penguins. IDs start at 1 and use ushort. X and Y are zero-based ushort offset coordinates. Bounds checks precede conversion from signed hex geometry so a move beyond the board cannot wrap to the opposite edge.

Each completed iteration owns one PenguinPosition array indexed by ID minus one. Its payload is four bytes per penguin. Frame zero uses a growable array during placement and closes when stepping begins. Movement updates one occupied-position set in placement order so later penguins see earlier moves. The viewer rebuilds its base-cell and aggregate indexes from the selected frame. Neither the simulation nor its history allocates a full board grid.

## Board dimensions use ushort

The engine accepts ushort width and height, and each read-only iteration reports both dimensions as ushort. Board cell lookups take ushort column and row. The engine enforces 1–65,000 cells per axis. Camera and axial arithmetic use signed intermediates to represent cells on either side of the origin.

## Maximum-size demo

The demo exercises both engine limits together: 65,000 penguins and a 65,000 × 65,000 grid for 1,000 steps. The playable hex has radius 32,499 and is centered at offset (32,500, 32,500), the same center used by movement. Placement samples random board coordinates and retries cells outside the hex or already occupied, keeping setup memory proportional to population.

## Extended demo and temporary fast playback

The maximum-size demo now runs for 100,000 steps. The initial placement and 100,000 completed snapshots contain about 26 GB of coordinates. During analysis, M temporarily selects 240 iterations per second. Playback follows elapsed time and displays the latest due iteration when drawing takes longer than a frame interval. Manual stepping still visits individual frames.

## Demo population for the 100,000-step run

The demo places 10,000 penguins on the 65,000 × 65,000 board. Its 100,001 frames hold 4,000,040,000 bytes of position data. The engine still supports up to 65,000 penguins.

## Smaller demo population

The demo now places 1,000 penguins. At four bytes per position, the initial frame and 100,000 completed steps hold 400,004,000 bytes of coordinate data.

## 250 × 250 demo and playback controls

The demo places 500 penguins on a 250 × 250 grid and records 1,000 steps. The 1,001 frames contain 2,002,000 bytes of coordinates. The temporary M shortcut has been removed. Keys 1–9 select playback speed and 0 pauses.

## Parameter-based demo setup

The demo now builds an `ISimulationParameters` instance and passes it to `CreateSimulation`, so the engine handles placement instead of the UI. The parameters use three equal sides of 125 cells because the renderer and heatmap only draw regular hexes. `GridDimensions` gives a 249 × 249 board. The UI's `HexFootprint` centers the same radius-124 hex on that board, so both layers use the same cells. If the sides differ, the UI throws at startup instead of drawing the wrong shape.

## Start menu with three simulation sources

The main menu now offers [1] Simulation from parameters, [2] Simulation from code, and [3] Demo simulation. All three produce an `ISimulationParameters` and use the same steps after that: validate, build the footprint, generate, show the summary, and analyze. The step count now comes from `SimulatedSteps` instead of a demo constant.

- `SimulationParameterForm` asks for one field per prompt, pre-filled with the demo values, and repeats a prompt until the input parses. It does not ask for the placement seed: the UI sets a random seed when it builds the parameters, because users want new layouts rather than to choose a seed. The code shown in the analysis view keeps the seed, so a run can still be reproduced. It does not ask for the distribution because only Uniform exists.
- The form now asks for all three side lengths (eight fields in total), and every prompt shows its allowed range. A prompt repeats until the value is within that range, so mistakes are caught at the field instead of after the whole form. Side C allows at most 65537 − max(A, B), which keeps A + C − 2 and B + C − 2 within `ushort`. The population allows at most the map's cell count, capped at 65535. Prefilled defaults are clamped to these limits. Wind speed must be 0 or more, and all decimals must be finite. Unequal sides pass the form but are still rejected by `HexFootprint`, because the renderer only draws regular hexes.
- The code option decodes through `ISimulationParametersCodec`, which is now registered in the UI container. An invalid code keeps the prompt open and shows an error.
- `Validate()` failures are shown on an error screen, followed by a return to the menu. So are boards wider than `MaxDimension`, which would otherwise wrap when converted to `ushort`, and hexes with unequal sides.
- `DemoScreen` gained a line-input prompt and an error screen. Its key loop is shared, so every screen redraws on resize. Escape in any prompt returns to the menu.
- Redirected runs skip the menu and render the demo overview as before.

## Parameter code in the analysis view

The analysis header now shows the run's parameter code next to its name: `Name: … Code: …`. Pasting it into Simulation from code recreates the same run. This works because placement is seeded and the codec stores floats by their raw bits. A temporary engine test confirmed that a decoded code gives the same frame zero and the same later frames. The header row was chosen because it has almost the full terminal width, while codes are 30–60 characters long and would be clipped in the Information panel. `IEnvironmentDrawer.Show` and `IFrameRenderer.RenderRows` take the code as an extra string argument. The UI encodes the code with `ISimulationParametersCodec` before opening the view.

The README now documents the parameter model, the `GridDimensions` formula, the code format, engine-side seeded placement, the 65,535 limits, and `null` for empty cells. Before, it still described `AddPenguin`, a 65,000 limit, and zero as the empty-cell value.

## Hex coordinates throughout the BL

The BL no longer uses offset or Cartesian coordinates. Before, positions were offset column/row pairs on the rectangle around the hexagon. Each penguin move converted them to axial and back, and the inside check, `GridDimensions`, and row-parity rules all existed only because of that rectangle.

- `PenguinPosition` is now `(ushort Q, ushort R)` and still takes 4 bytes. The origin is the hexagon's bottom-left corner. R counts rows upward, and Q counts the top-left-to-bottom-right diagonals to the right. This origin keeps every coordinate non-negative, so storage stays `ushort` without sign handling. Neighbors are (±1, 0), (0, ±1), and ±(1, 1).
- The new `IHexMap` / `HexMap` owns all geometry:
  - side lengths, `MaxQ` (A + C − 2) and `MaxR` (B + C − 2)
  - `CellCount`, which uses `long` because the old `int` formula overflowed for large sides
  - `Center`: the hexagon is point-symmetric, so its center is (MaxQ / 2, MaxR / 2), rounded down
  - `Contains`: three range checks, one for each pair of opposite sides
  - `Distance`: max(|Δq|, |Δr|, |Δq − Δr|)
  - `SquaredEuclideanDistance`: Δq² − ΔqΔr + Δr², which the movement rule uses to break ties
  - `GetNeighbors` and seeded `GetRandomPosition`
- `HexMapTests` check all of this against brute force for every side combination from 1 to 6. That covers the cell count, side lengths, corners, the center, and breadth-first distances.
- `IEnvironment` exposes `Map` instead of `Width`/`Height`. Its indexer takes a `PenguinPosition`. `IPenguin.Move` receives the map instead of a width and height. `ISimulationParameters.GridDimensions` has been removed.
- `SimulationParameters.Validate` builds a `HexMap`, which checks the side lengths and the new coordinate limit. `ISimulationEngine.MaxDimension` became `MaxCoordinate`.
- `Simulation`'s two constructors now share one private constructor, so the setup is no longer duplicated.
- `HexCell` moved to the UI (`PengSim.UI.Map`) because only drawing code still uses it. `HexFootprint` is built from an `IHexMap` and converts map positions to centered drawing coordinates. This conversion only shifts the origin and flips R. The camera's square screen grid stays in the UI as a display concern. The UI shows the camera center in map coordinates (q, r). The summary shows the map side and cell count instead of a grid size.

## Fast run or progress bar

After a simulation is chosen and validated, the UI asks how to calculate it: Enter runs all steps at once with `ISimulationEngine.Exec()`, and P runs them one at a time with `Step()` and the progress bar, as before. Escape goes back to the menu. The fast mode only shows a static "Calculating all steps…" panel, so it skips the progress redraws and the per-step stopwatch reads. Redirected runs always use the fast mode. The summary screen after the run shows the same timings in both modes, so the two can be compared.

## BL documentation and readability pass

Inline comments in the BL were replaced with descriptive names (for example `isBetweenSidesA`, `stepsToCenter`, `previousPositions`) or moved into `<remarks>`. Every type, member, and field now has a doc comment, and implementations use `<inheritdoc />`. Several doc comments were wrong and have been corrected:

- The codec's remarks described a fixed-point float format with `FixedPointScale` and `SignedOffset`, and an optional seed. None of these exist: floats are stored as their raw IEEE 754 bits. The remarks now describe the real format.
- `CreateSimulation(string)` claimed to return "the created simulation object". It returns the engine.
- `IPenguin.Id` mentioned an occupancy grid that no longer exists. It now says the ID is the 1-based index into each step's positions.
- `SimulationParameters` said it was "typically read from JSON". It is entered in the UI or decoded from a code. An unused `System.Text.Json` using was removed.

Small code changes made along the way:

- The codec no longer maps the wind direction to (-180, 180] before encoding. That only mattered for the old fixed-point range, and with raw bits it could add rounding errors. Old codes still decode the same way.
- `Decode` now requires exactly ten segments instead of at least ten, so codes with trailing extra segments are rejected.
- `Simulation` dropped the unused `SimulationCode` property and the private constructor that existed only for it. `Parameters` is now a private field.
- `SimulationEngine.Step` and `Exec` share a guard helper that uses braces, as the repository conventions require.

## Clearer code errors, printed code, and parameter tests

- The code prompt now shows the exception message from `Decode` instead of a generic text, such as the expected segment count or which value is out of range. `DemoScreen` wraps long errors over several lines so they are not cut off at the panel edge.
- After the app exits, the code of the generated run is printed to the normal terminal, so it can be copied after the alternate screen closes. The analysis header still shows it as well. Nothing is printed when the user quits from the menu without generating a run.
- `ISimulationEngine.CreateSimulation(string code)` stays, even though the UI decodes codes itself. Future modules will connect to the engine and start runs from codes.
- New tests cover the codec (wrong segment count, empty code, non-hex segments, values that overflow a `ushort`, NaN floats, a side of 0, an unknown distribution, normalizing a negative wind direction, and round trips of the demo and boundary parameters) and `SimulationParameters.Validate` (each rule, plus a population that fills every cell).
- The README now describes the three-side form, the range hints, the Enter/P run choice, and the printed code.

## The UI creates simulations through the engine

The code menu entry now passes the pasted code straight to `ISimulationEngine.CreateSimulation(string)` instead of decoding it in the UI. This uses the same entry point that future modules will use. The parameter form and the demo still call `CreateSimulation(ISimulationParameters)`.

- `ISimulationEngine` gained `Parameters`, the validated parameters of the active run, or null before creation. The UI reads the step count and the code it displays from there, so the shown code always describes the run that was calculated.
- The simulation is now created right after the menu choice, before the Enter/P run-mode prompt. Invalid parameters or codes are caught at that point. The footprint is built from `engine.Iterations[0].Map`, and unequal sides are reported on a "Cannot draw this map" screen.
- Creation time is still counted in the "Elapsed" total, but is now measured separately and added to the step time.

## Hexes with unequal sides

The renderer now draws any hex with sides A, B, and C, so the form's three side lengths and codes with unequal sides run instead of ending on an error screen.

- `HexRegion` changed from a center and radius to a range for each of Q, R, and S = −Q − R. Every hexagon whose opposite sides are equal is exactly such a set, and a regular hex of radius n has all three ranges at [−n, n]. The region provides containment, a one-cell expansion, the cells of a row, and the screen column range.
- `HexFootprint` builds the region straight from the `IHexMap` bounds: Q in [0, MaxQ], R in [0, MaxR], and the map's R − Q in [−(A − 1), B − 1], shifted by the center and with R flipped. The equal-sides check and the square storage grid were removed. `ClampToBounds` keeps the camera inside the screen rectangle around the region.
- `HexHeatmap` measures each zoom level's region by converting the perimeter cells (both ends of every row, and the full top and bottom rows) with `ToLevel` and taking the ranges. The old radius only scanned row ends; the full top and bottom rows were added because the cube-rounding correction can shift R inside a row. `FitWorld` now takes a column and row budget instead of a radius. Each level caches its column width, so the per-frame overview fit does not loop over rows.
- The aggregation lattice stays anchored at the map center. That hexagon is point-symmetric even with unequal sides, so opposite sides get the same padding at coarse levels. A corner anchor (or 7-cell clusters) was considered: neither makes a side exact, because hex buckets have zigzag edges, and 7-cell clusters would also rotate the lattice by about 19° per level.
- The world border is now "inside the region expanded by one cell, but outside the region". For regular hexes this is the same as the old "distance == R + 1".
- The camera's staggered offset conversion moved into `MapCamera` and no longer depends on the hex radius. `HexCell.DistanceTo` became unused and was removed.
- The summary screen shows all three sides. The "Cannot draw this map" screen was removed.
- Regression check: the redirected overview of the 125/125/125 demo is identical to the output from before the change, once penguin glyphs and the code are normalized.

## Wind direction keeps in-range angles exactly

`SimulationParameters.WindDirectionDegrees` used `(value % 360 + 360) % 360`. The `+ 360` ran for every angle and rounded at the float spacing near 360 (about 0.00003°), so 0.00001 became 0 and 1.1 became 1.1000061. The code then stored the changed value.

- The setter now adds 360 only when the remainder is negative. Float `%` is exact, so angles in [0, 360) are kept bit for bit.
- A tiny negative angle such as -0.00001 still rounds up to exactly 360 when 360 is added. It is mapped to 0, so the stored angle stays in [0, 360).
- Tests check that in-range angles keep their exact bits, that 725 and -0.00001 normalize to 5 and 0, and that 0.00001 survives a codec round trip.

## Shared run workflow moved out of Demo

Parameter runs, replay codes, and the built-in demo all go through the same menu, run-mode prompt, progress screen, and analysis view, but the workflow lived in `Demo/` with demo-prefixed names.

- The workflow moved to `Session/` (`PengSim.UI.Session`): `MenuChoice`, `RunMode`, the parameter form, the screen, the progress record, and the orchestration.
- Types that serve every run were renamed: `SimulationDemo` → `SimulationSession`, `DemoScreen` → `SessionScreen`, `DemoProgress` → `RunProgress`, with their interfaces.
- The demo parameters and name moved from the session into the static `Demo/DemoPreset`, the only demo-specific piece. `MenuChoice.Demo` and the menu text keep the word, because that entry is the demo.
- Behavior is unchanged.

## Heatmap grouping from the center outward

The old cube-coordinate rounding broke equal-distance ties in axis order. At L3 a 100/100/100 map reached radius 12 on Q and 13 on R and S, giving the overview unequal edges.

`HexGridScale` now chooses the nearest coarse center using exact squared distances. A tie goes to the innermost hex ring. Ties within one ring use a consistent turn around the map center, so rotating the base grid rotates the assignments. Only playable cells contribute, so the outer groups can be partial. The outline follows the measured bucket bounds, and each penguin contributes once per level.

## Enter opens analysis

The completion screen offers Enter to open analysis, matching the key used to confirm simulation parameters and start a fast run. A remains a shortcut and Q exits from the summary.

## Shuffled move order and one shared Random per run

Penguins moved in ID order in every step, so low IDs always got the first pick of free cells. That bias is unrealistic.

- `Simulation` now owns one `Random` field, seeded once from `ISimulationParameters.Seed`. All random draws in a run must use it so that a parameter code reproduces the whole run. Placement no longer creates its own local `Random`.
- Before each step, `Step` shuffles a reused ID array in place with `Random.Shuffle`, then moves the penguins in that order. Positions are still written by ID, so frames keep consecutive ID order. Penguins that have not moved yet keep their old cell in the occupancy set.
- The `ISimulation.Step` and `ISimulationParameters.Seed` docs now describe the shuffle and the run-wide seed.
- Placement draws the same sequence as before, so frame zero is unchanged. Later frames differ, so existing parameter codes replay differently from step 1 onward.
- `PenguinDistributionSeed` was renamed to `Seed`, because it now seeds every random draw in a run, not only the placement. The code segment keeps its position, so existing parameter codes still decode.

## Penguin kind chosen by the UI through a factory

`Simulation` created every penguin with `new CenterApproachingPenguin(id)`, so the movement behavior was fixed inside the BL. Upcoming penguin kinds need the caller to choose.

- New `PenguinKind` enum and `PenguinFactory` in `Model/Penguins`, with the `IPenguinFactory` contract. The factory is a global singleton (`PenguinFactory.Instance`, private constructor) and maps each kind to its penguin class.
- `ISimulationEngine.CreateSimulation` (both overloads) and the `Simulation` constructors take a `PenguinKind`. `Simulation` creates all penguins of a run through the factory.
- The UI injects the kind per menu entry: `SimulationSession` has one constant for parameter runs and one for code runs, and `DemoPreset.PenguinKind` serves the demo and the redirected overview. All three use `CenterApproaching` for now.
- The kind is not part of `ISimulationParameters` or the parameter code. A code replays the same run only with the same kind. Random draws are unchanged, so existing codes replay as before.

## Environment variables as functions of the step

Wind direction, wind speed, and air temperature were single floats for the whole run. They are now functions of the step index, so a run can model trends, day/night cycles, or a sudden storm, and the replay code still describes the run completely.

- `IEnvironmentFunction` has a kind, integer coefficients, and `Evaluate(int step)`. The kinds are `Constant` (value), `Linear` (start, change, duration), `Sine` (offset, amplitude, period, shift), and `Step` (before, after, switch step). The class comments give each formula and a worked example. `EnvironmentFunctionKind` values are part of the code format and are set explicitly.
- Coefficients are stored as `int`, not as floats. Value coefficients are in hundredths (`IEnvironmentFunction.ValueScale = 0.01`), and step coefficients are whole steps. The integers are the single source of truth, so a decoded function evaluates bit for bit like the original.
- A slope is a change over a duration, because an integer slope per step would be too coarse (0.01 per step is already 1800 over 180,000 steps). The trend continues past the duration.
- `EnvironmentFunctionFactory` creates a function from a kind and coefficients. It fills missing trailing coefficients with zero and rejects unknown kinds and surplus coefficients. Each constructor checks its own step coefficients: duration ≥ 1, period ≥ 2 (with 1, every step hits a zero of the sine), shift within [0, period) so each curve has one code, and switch step ≥ 0.
- Codec: the code still has ten `y`-separated segments. An environment segment is the kind followed by its coefficients, separated by `z`, with trailing zero coefficients left out. Negative coefficients are written as `n` plus the hex magnitude, because two's complement would take eight characters. The marker was first `-`, but a minus splits the code into several words, so a double click no longer selected the whole code; `n` is a letter, not a hex digit, and not a delimiter. The decoder reads the magnitude as unsigned, so two's-complement forms such as `FFFFFE0C` are rejected instead of being read as -500. A sine of -5.00 ± 3.00 °C with a 24-step period is `2zn1F4z12Cz18`. Codes from before this change no longer decode.
- `SimulationParameters.Validate()` evaluates wind speed and temperature at every step from 0 to `SimulatedSteps` and rejects values outside [0, 120] m/s (432 km/h, above the strongest katabatic winds) and [-90, 60] °C (the coldest measured temperature is -89.2 °C). Checking evaluated values covers every function kind without per-kind rules. Negative wind speed is rejected, not clamped, so a sine that dips below zero shows up as an error. Wind direction has no range. The old float normalization in the `WindDirectionDegrees` setter was removed.
- The weather is evaluated once per step and never stored. `Simulation.Step` calls `IWeatherProvider.GetWeather` with the index of the frame it is about to produce and passes the resulting `Weather` (direction, speed, temperature) to every penguin's `Move`. Frame 0 therefore corresponds to the weather at step 0. At 3000 penguins and 180,000 steps, evaluating once per step costs about 10 ms in total; evaluating per penguin would mean about 1.6 billion `sin` calls. Storing the weather would cost only 24 bytes per step, but it would duplicate what the function and the step index already determine, and the history keeps positions only. The UI can recompute any step through the same provider.
- `WeatherProvider` wraps the wind direction into [0, 360) and passes speed and temperature through. It adds 360 only to negative remainders, so in-range angles keep their exact bits. In `double`, only angles closer to zero than about 2.8e-14 round up to 360 and are mapped to 0; the old `float` version did this for anything below about 0.00003, so -0.00001 became 0. A replay code cannot hold such tiny angles, since its smallest step is 0.01°; they only come from floating-point noise, where 0 is correct.
- The codec and the factory are stateless singletons registered in `SimulationModule`. `SimulationEngine` receives the codec through its constructor and decodes codes itself. The static codec field and the `Simulation(string)` constructor were removed.
- UI: the parameter form keeps eight fields. Fields 6–8 (wind direction, wind speed, temperature) each ask for the function kind (by number 0–3 or by name) and then that kind's coefficients. `EnvironmentFunctionForm` holds these prompts and builds the function through `IEnvironmentFunctionFactory`, so the UI does not depend on the concrete function classes. Value prompts accept decimals, say "rounded to 2 decimals", and round half away from zero to hundredths with `decimal`, because `double` cannot hold most decimal fractions exactly. Step prompts only accept what the constructors accept. Value ranges are left to `Validate()`, whose message ("At step 12, the value must be between 0 and 120") the session already shows as "Invalid parameters". The shared prompt loop moved from the form into `FormPrompt`. The longer prompts did not fit on one line of the 54-column input panel, so `SessionScreen.DrawInput` now wraps the question like it already wrapped errors, at the panel width for the current terminal size.
- The playback shows the weather of the selected frame in the Information panel, for example "Wind: 271.50° W, 12.25 m/s" and "Air: -5.00 °C". `ISimulation` and `ISimulationEngine` expose the run's `IWeatherProvider`, `IEnvironmentDrawer.Show` receives it, and `EnvironmentDrawer` evaluates it for the selected iteration on every redraw, so nothing is stored. The weather lines come right after the position, because a short panel cuts off its last lines. They use a decimal point like the form, whatever the system culture. Narrow terminals stack the maps without an Information panel, so they do not show the weather.
- The form infers its precision from `IEnvironmentFunction.ValueScale` instead of its own constant: the stored units per value are the rounded inverse of the scale (the inverse of the double 0.01 is not guaranteed to be exactly 100), and the decimal places and the "rounded to 2 decimals" note follow from it.
- Every form prompt shows the answers given so far above the question, one line per field, and the environment field being entered shows its coefficients as they are entered, such as "Temperature: sine, middle -5.00 °C, swing 3.00 °C". `ISessionScreen.ReadLine` takes these lines. Each kind's coefficients are described once in a table in `EnvironmentFunctionForm`, which drives both the prompts and these summaries.
- Steps at which something changes are limited to the entered number of steps, so the change happens inside the run: the linear duration is 1 to the simulated steps, and the step function's switch step is 0 to the simulated steps. This applies to the form only. Codes can still hold larger values, which `Validate()` accepts.
- `SimulatedSteps` is capped at `ISimulationParameters.MaxSimulatedSteps` (5,000,000), checked in `Validate()` and used as the form's upper bound. The range check evaluates the environment functions at every step, so without a cap a code with `int.MaxValue` steps never finished validating: the `int` step counter overflowed and the loop condition stayed true. The cap is far above the planned 180,000 steps and keeps validation in the millisecond range.
- The four function types are `sealed record`s, so `SimulationParameters`, itself a record, compares by value again. As classes, two parameter sets with identical functions were unequal, because the functions compared by reference. `Coefficients` is computed on each access instead of being stored, because record equality includes every instance field, and a stored list would still compare by reference. The records are not positional: their state lives in private fields set by the validating constructor, so a `with` expression cannot skip the coefficient checks. The codec round-trip test now compares whole parameter sets with `Assert.Equal` instead of field by field.
- The demo preset uses constant functions with the same values as before: no wind and -20.00 °C. Its code now ends in `y0y0y0zn7D0`.
- No random draws were added, so the draw sequence is unchanged.

## Optional state log and penguin kind in the parameters

Runs can log every penguin's state per step to a file, for analysis outside the app. Penguin kinds now carry different state (body mass, temperature, later hunger or energy), so the log has to adapt to the kind.

- `LoggingKind` (`None`, `Csv`, `Parquet`) is passed to `ISimulationEngine.CreateSimulation`. It is not part of the parameters or their code, because it does not change the run. `LoggerFactory` (registered in Autofac, like `PenguinFactory`) creates the logger; `None` gives `NullSimulationLogger`, which does nothing.
- Penguins describe their own state through `ILoggable`, which `IPenguin` extends: `StateColumns` names the values and `WriteState(Span<double>)` copies them. Every penguin of a kind returns the same columns, and `Simulation` passes those of penguin 1 to the factory. The logger never knows the penguin types.
- Every row starts with fixed base columns defined in `ChannelSimulationLogger`: step, wind speed, wind direction, temperature, penguin ID, R, and Q. The penguin's state columns follow. The initial placement is logged as step 0, so a run with N steps logs N + 1 steps.
- Writing happens on a background task. `Log` copies the state into a pooled array on the simulation thread, because the penguins change it in the next step, and passes it with the step's weather and positions through a bounded channel of 64 steps. Positions are not copied, because recorded frames never change. When the writer falls behind, `Log` waits, so memory stays bounded at the planned 3000 penguins and 180,000 steps. The background task starts with the first `Log`, after the derived constructor has opened the file. A writer error completes the channel with that exception, so `Log` and `Dispose` fail instead of blocking.
- `CsvSimulationLogger` writes to `logs/csv/run_<date>_<time>.csv` with the invariant culture, since the comma is the separator and the system culture may use a decimal comma. `ParquetSimulationLogger` writes to `logs/parquet/run_<date>_<time>.parquet` with typed columns (step `int`, ID and position `ushort`, weather and state `double`) and row groups of whole steps, about 1,000,000 rows each. File names include milliseconds and are opened with `CreateNew`, so runs never overwrite each other. Paths are relative to the working directory.
- `ISimulation` and `SimulationEngine` are disposable. `CreateSimulation` creates the new run first and then disposes the old one, so invalid parameters keep the active run. Disposing waits until the log is completely written; Autofac disposes the engine with the container in `Program.cs`.
- `PenguinKind` moved from a `CreateSimulation` argument into `ISimulationParameters`, so a code now replays the same penguin kind. The code has eleven segments; the kind is the sixth, after the distribution. All earlier codes are rejected, and the demo code changes accordingly. `Validate()` rejects undefined kinds. The parameter form asks for the kind as field 5 of 9, by number or name, listing the choices from the enum.
- The UI first used `LoggingKind.None` for every run; see the next section for the logging prompt.
- Logging draws no random numbers, and the draw sequence is unchanged. Existing runs differ only because their codes must be re-entered with the new segment.

## Logging chosen in the UI and a random placeholder penguin

- Both forms now ask how the run is logged: 0 None, 1 Csv, 2 Parquet. `FormPrompt.AskLoggingKind` holds the prompt, and maps the numbers explicitly, so reordering `LoggingKind` cannot change their meaning. The parameter form asks it as field 10 of 10 and returns it next to the parameters, as `(Parameters, LoggingKind)`. The code form first decodes the code with `ISimulationParametersCodec` (which also validates it), so a wrong code is reported before the logging question; Escape at the logging question goes back to the code. The choice is not part of the parameter code, because logging does not change the run and a replay can use another format.
- The demo and the redirected overview never log (`SimulationSession.DemoLoggingKind`), so profiling runs write no files.
- `DumbThermoPenguin` no longer approaches the center. Each step it picks one of its neighbor cells or its own cell with the same chance and stays when the picked cell is taken. A move lowers body temperature and mass by a share of the gap between body and air temperature, scaled up by the wind speed. Every penguin on a neighbor cell of its new cell then adds 0.02 °C, up to 40 °C, so a penguin that cannot move does not warm up forever. Its cell is not counted as a neighbor of the cell it moves to.
- Exception to the reproducibility rule: as a placeholder, `DumbThermoPenguin` draws from `Random.Shared`, as agreed with the user. Runs with this kind do not replay from their code. `CenterApproaching` runs and all placement draws are unchanged. A real kind that moves at random needs the shared `_random` passed to `Move`.
- `PengSim.BL` now makes its internals visible to `PengSim.BL.Tests`, so the penguin's `Move` and `WriteState` can be tested directly.
- `logs/` was added to the `.gitignore`, which now sits at the repo root, so log folders are ignored wherever the app runs. Logs are written relative to the working directory.

## Logging only every Nth step

- `ISimulationEngine.CreateSimulation` takes a `logInterval` next to the `LoggingKind`. Only steps that are a multiple of it are logged: 1 logs every step, 10 logs steps 0, 10, 20, and so on. Like the kind, it is not part of the parameter code, because it does not change the run. Values below 1 throw an `ArgumentOutOfRangeException` before any file is created.
- `Simulation.LogIfDue` skips the other steps before they reach the logger, so a skipped step costs no state copy, pooled array, or channel entry. The loggers are unchanged; the `step` column already holds the real step index, so the gaps are visible in the file.
- The last step is always logged, so the final state is in every log, even when it is not a multiple of the interval. With 1005 steps and an interval of 10, the log holds steps 0, 10, …, 1000 and 1005. The last interval can therefore be shorter than the others. This was first left out to keep the steps evenly spaced, and then added on request.
- UI: `FormPrompt.AskLoggingKind` became `AskLogging`. After the kind it asks "Log every Nth step" from 1 to the run's step count, unless the kind is None. The parameter form asks both under field 10; the code form asks them after the code decoded, using the decoded step count. The demo uses kind None and interval 1.
- `SimulationEngineTests` checks that intervals below 1 are rejected without replacing the run, and that the interval does not change how many frames a run records. A temporary test confirmed that a 25-step CSV run with interval 10 logs exactly steps 0, 10 and 20.

## Placeholder penguin removed

`DumbThermoPenguin`, its `PenguinKind.DumbThermo` entry, and its tests were removed. It only served to test the state log with a kind that has state columns. With it, the `Random.Shared` exception to the reproducibility rule is gone, and every run replays from its code again. Codes with penguin kind 1 are now rejected as an unknown kind. `CenterApproaching` logs no state columns, so until a real kind with state exists, logs hold only the base columns. `InternalsVisibleTo` for the test project was removed with the tests that needed it.

## Penguin start distributions as strategies

- Placement now draws its cells from an `IPenguinDistribution` instead of calling `IHexMap.GetRandomPosition` directly. Choosing where penguins tend to start is not map geometry, so it does not belong in `HexMap`; each distribution is its own class in `Model/Distributions`. `GetRandomPosition` stays on the map as a geometry primitive.
- `PenguinDistribution` gained `Cluster` (value 1). `PenguinDistributionFactory` (singleton in `SimulationModule`, behind `IPenguinDistributionFactory`) creates the matching class from the kind, the map, and the run's random source. Distributions that need randomness take the `Random` in their constructor, so `Sample()` has no parameters.
- `SimulationEngine.CreateRun` now validates the parameters, creates the `HexMap` and the run's `Random` seeded from the parameters, creates the distribution, and hands all three to `Simulation`. The engine builds them because the distribution needs the map and the random source before the run exists. `Simulation` keeps the same `Random` in `_random`, so placement and the move order still draw from one shared source in the same order. `Simulation` no longer validates on its own; it expects validated parameters.
- `UniformDistribution.Sample` calls `map.GetRandomPosition(random)`, so uniform runs draw exactly as before and existing codes replay unchanged. `ClusterDistribution` sorts every map cell by distance to (m/2, m/2), with m = min(MaxQ, MaxR), and hands them out closest first. It draws nothing from the run's `Random`, so it never repeats a cell and placement never rejects.
- `Normal` and `MultiCluster` were dropped again before they were implemented, to keep the scope to `Uniform` and `Cluster`. `Cluster` therefore has value 1 instead of 2.
- The `PenguinDistribution` enum moved to `Model/Distributions` (namespace `PengSim.BL.Model.Distributions`) next to its strategies, and `SimulationParameters` moved to `Model` (namespace `PengSim.BL.Model`). The empty `Model/Parameters` folder is gone, so folders and namespaces match again.
- Tests that used distribution 1 as an unknown value now use 255 (`FF` in the codec test).
- `SimulationParameterForm` asks for the start distribution as field 5 of 11, by number or name, right after the population. The penguin kind and the distribution share one generic prompt, `AskChoice<TEnum>`, that lists the enum's values, so new distributions or kinds appear without changing the form.

## 2026-12-03 — Plan movement before resolving conflicts

Simulation.Step samples the weather once and shares the previous read-only frame with all penguins. Parallel.For ranks seven choices per ID. The demo prefers fewer hex steps to the center, then standing still over a sideways move, then shorter straight-line distance. The map's neighbor order breaks exact ties. Missing edge neighbors occupy trailing null slots.

Only the sequential resolution phase changes occupancy. Unprocessed penguins retain their cells until their turn, and vacated cells become available immediately. Placement and the per-step shuffle consume the same seeded random draws as before. Preference tuples expire after the step. History retains only the resulting positions in ID order.

Move planning caps its parallel workers at the detected number of physical CPU cores minus two, with a minimum of one. This follows the headless benchmark on the 12-core development machine, where ten workers gave the fastest median complete step for 10,000 penguins. Core topology is queried once. If it is unavailable, planning uses one worker.

The recording phase passes the resolved position snapshot and the frozen weather to the interval logger, so logged frames match playback for both uniform and clustered starts.

## Tracking penguin 1 in playback

Each selected frame supplies the first ID-ordered position to both map panels. At each panel's zoom level the renderer projects it into the same bucket as the population count and draws a light-green 1 above the density and camera overlays. The digit also identifies the penguin in plain terminal output.

## Minimal huddle experiment

Kind 2 uses an abstract score to study group formation. Each visible bird contributes X/d at hex distance d from a candidate cell, plus Y/d on the exact upwind ray when wind is present. Both contributions stop after ring five. Visibility is measured from the deciding bird's starting cell and excludes itself. Integer comparisons use a common denominator of 60. Defaults are X=2, Y=1 and Z=10 hex steps. Temperature has no role in this rule.

Each bird ranks staying and the initially vacant neighboring cells. It stays on a tied local maximum. When every score is zero it approaches the nearest visible bird (lowest ID breaks ties), or explores a random direction if alone. Before each parallel planning phase, kind 2 shuffles six headings per bird in ascending ID order using the simulation RNG. The shuffled headings resolve equal movement choices. The serial move-order shuffle and collision resolution follow planning. Existing center-demo codes retain their original draw sequence.

MinimalHuddle codes append three required hex segments X, Y and Z. The built-in demo now runs this rule with wind at 5 m/s.

## Accumulated wellbeing and shelter search

Kind 3 introduces signed exposure to give birds a reason to leave a locally stable huddle. Five ring weights decay as 1/d with the same magnitude for occupied and empty slots. Off-map slots are exposed. A bird perceives other birds within Z hexes from its start. Each bird first checks staying and then its free neighbors. A local field qualifies if the forecast W + H × F is strictly positive. It stays if possible, otherwise it takes the highest-scoring qualifying neighbor. If none qualifies it searches for free fields adjacent to a visible group of at least two neighboring other birds. It considers paths of up to Z steps, preferring the nearest qualifying group field and otherwise the nearest group field strictly better than its best local option. The first step may be colder. With no reachable improvement it explores a random free direction. An entirely blocked bird stays. A collision on the chosen shelter route leaves it in place until the next planning phase.

After collision resolution, each bird accumulates exactly one final score in parallel. Step zero starts at zero. Fixed-point units of 1/60 preserve all ring fractions, with a 64-bit accumulator. Logs include the balance, field score and planned stage. Position history is unchanged. The run shuffles headings in ID order, then shuffles move order as before. Codes for kinds 0 and 2 retain their behavior. New kind 3 codes carry X, Y, Z and H. The demo uses kind 3.

## Persistent group target experiment

Kind 4 (PersistentHuddle) remembers the chosen group-edge cell between consecutive stage-two decisions. It checks the group's presence, vacancy, visibility, a free route of at most Z steps and improvement over the bird's current field before committing to the next step. Local wellbeing decisions take priority. Losing a target triggers the original group search in the same turn. Only the destination is retained and each turn uses the current occupancy to route around other birds. This uses no additional random draws. Kind 3 preserves the previous rule and its replay codes for paired comparisons.

Open question for the next experiment: how should a bird on the windward edge find shelter when the huddle blocks its view of the leeward side? Currently perception uses hex distance Z. Occupied cells block movement, while group detection and field evaluation can use birds beyond those cells within Z.

## Direct group approach experiment

Kind 5 separates the expected value of a visible group-edge field from the ability to reach it. A new target must improve on the current cell. Highest field score wins, then shortest hex distance, then axial coordinates. A remembered target stays preferred while free, visible at a group edge and better than the current field. The bird picks the initially free neighbor with the smallest squared straight-line distance to the target, even when the best available step is sideways or temporarily farther away. Equal steps use the existing seeded direction order. The bird can approach a destination behind an obstacle and can oscillate there. Stage one still takes priority. Kind 5 adds no random draws and uses the same X, Y, Z and H code segments as kinds 3 and 4. Older codes select their original behavior.

## Fresh target selection on a larger map

Kind 6 (ReevaluatingHuddle) uses the direct one-step approach of kind 5 and chooses the highest-scoring visible group-edge field afresh each turn. It uses no additional random draws and leaves kind 5 codes replayable. The comparison run uses 500 birds on a map with side lengths of 100, seed 42, Z = 10 and H = 4. Distribution 2 samples with the run RNG from the central hexagon with side lengths of 50. For other maps it halves each side length and rounds up. Its capacity is validated before placement. The new distribution does not change the draw sequence of existing codes.

## Density in group search

Kind 7 ranks visible group-edge targets first by the number of visible birds within three hex steps, then by field score and the existing distance and coordinate tie breakers. The current cell sets the minimum rank for an improvement. The target is recalculated each turn. The rule uses the same random draws as kind 6 and has a separate replay code.

## Shelter around visible targets

Kind 8 chooses a fresh group-edge target using the same weighted rings as the wellbeing field score. Sight range Z bounds which targets and groups the bird can discover. For a visible target it evaluates up to five rings from the destination, including shelter beyond Z from its current cell. Nearer ring positions weigh more, and wind adds the upwind term. A distant field beats a closer field when its score is higher. Ties still favor the closer one. The bird takes one free step toward the chosen field. Movement and random draws follow the prior direct approach.

## Choosing the leeward side

Kind 9 requires an improved field score before applying the stage-two leeward bonus. The bonus uses Y times the positive difference between occupied upwind and downwind slots over the same five weighted rings. Wind activates the bonus and the bird's own current position is excluded. It only changes target ranking. The bird still rechecks its goal each turn. The demo and the parameter form for kind 9 default to Z = 15. Sight still uses hex distance and occupied cells are transparent to target discovery. Older codes retain their behavior and the new rule uses the same random draws.

## Following the huddle edge downwind

Kind 10 requires strictly positive forecast wellbeing at a visible destination in stage two. It ranks eligible fields by occupied and empty slots over the five weighted rings and the leeward bonus. Failing that, stage three takes the free neighboring cell with the greatest positive downwind projection that shares a neighboring group member with the current cell. A group member must itself touch another bird besides the observer. The projection uses the actual wind bearing. At 180 degrees downwind is north. Stage four uses the existing seeded random fallback if there is no suitable edge step. No additional random draws are needed. The demo now uses south wind, kind 10 and Z = 15.

## Gathering before windward edge exploration

Kind 11 keeps the local wellbeing rule and prioritizes positive recovery in stage two. A downwind edge step is available only with eight other birds within two hex steps and continued contact with a member of the same group. If no such step is possible, stage two also accepts strictly better fields with a still-negative forecast and can use a lone visible bird as a gathering point. These changes let sparse birds collect without requiring fully formed shelter in advance. The random fallback and seeded draw order are preserved. Kind 10 retains its original behavior.

## One class per huddle kind

Kinds 3 to 11 used to share one `WellbeingPenguin` class that switched on its kind in about ten places. Each kind is now its own class, for example `DenseEdgeHuddlePenguin` for kind 11, so a rule can be read in one file. The abstract `WellbeingPenguin` keeps what all of them share: wellbeing, field scores, local stay-or-step, and the order of stages. A kind overrides `FindShelterStep` and optionally `FindEdgeStep` and `ScoresTargetsFromTarget`. Shared building blocks, such as target collection, path search, target ranking, the leeward bonus and edge following, are protected helpers on the base class. The kind-2 class is now `LegacyHuddlePenguin`, and `MinimalHuddlePenguin` is kind 3. `PenguinKindExtensions` replaces the repeated lists of huddle kinds in the factory, codec, parameter validation and form. `HuddleScoring` holds the ring depth and fixed-point scale both scores use.

Movement and random draws are unchanged, so existing codes replay the same runs. Every kind now stores its last shelter target, but only kinds 4 and 5 read it, as before. The logged `planning_stage` now has one meaning for all kinds (`PlanningStage`): 1 local, 2 shelter, 3 edge following, 4 exploring. Kinds 3 to 9 used to log exploring as 3.

## Named hyperparameters

The neighbor weight, wind weight, sight range and forecast steps were called X, Y, Z and H in comments, messages and the parameter form. They are fixed for a run, so they are now called hyperparameters, and code, messages and the form use their full names, matching the properties of the record, now named `HuddleHyperparameters`. `ISimulationParameters.Huddle` is now `Hyperparameters`. The form still takes the same four numbers in the same order, and the parameter code is unchanged. Earlier sections keep the letters as a historical record.

## One log folder per run

A log used to be a single file named after its start time. Every row repeated the step's weather for each penguin, and nothing in the file identified the run. Each run now writes to its own folder, `logs/<format>/run_<local time>/`, with three files. `replay.txt` holds the parameter code as `key: value` lines, followed by the kind, hyperparameters, seed, steps, log interval, map, population and distribution. The log interval is not part of the code. `environment.<format>` has one row per logged step with the step and weather. `penguins.<format>` has one row per penguin and logged step with the step, ID, position and state columns. Join the two on `step`. The engine encodes the run's code and passes it to the logger with the parameters, as a `RunDescription`. Both Parquet files write row groups of the same whole steps. The simulation and its random draws are unchanged.

## Command line

`PengSim.CLI` is adapted from the CLI on `feature/noah-penguins`. It keeps argument parsing, the environment function syntax (`constant:-20`), progress output and the Autofac setup. It does one thing: run and log a simulation, without a command name. `--log` and `--log-interval` are required, because the command line exists to produce logs. The parameters come either from `--code` or from one option each. Hyperparameters follow the kind in `--kind`, such as `denseedgehuddle,12,3,41`, in a fixed order: neighbor weight, wind weight, sight range, forecast steps. Values left off keep the kind's defaults. With `--code`, `--kind` must match the code's kind and replaces only the given values of the code's hyperparameters. A hyperparameter search can keep one code and vary the suffix, and the printed code and `replay.txt` record the values used. Separate options per hyperparameter were replaced by this form. `PengSim.CLI.Tests` covers option reading, overrides and the rejected cases. Any unread option is reported as an error, so typos and options that do not apply are not silently ignored. The other branch's per-kind setting tables were dropped, because the huddle kinds keep their hyperparameters in the code. Separate encode and decode commands were tried and removed again to keep the tool to a single purpose.

## Hyperparameters inside the kind segment

Codes used to append the hyperparameters as extra segments, so their length depended on the kind: 11 segments for kind 0, 14 for kind 2, and 15 for kinds 3 to 11. Now every code has 11 segments. The kind segment holds the kind followed by its hyperparameters, joined with `z` like the coefficients of an environment segment, in the fixed order neighbor weight, wind weight, sight range, forecast steps. For example, `BzCz3z29z4` is kind 11 with 12, 3, 41 and 4. `PenguinKindExtensions.HyperparameterCount` says how many values a kind takes: none for kind 0, three for kind 2, four for kinds 3 to 11. The encoder writes all of them. The decoder also accepts fewer, and the missing trailing values take the kind's defaults, so `Bz5` is kind 11 with neighbor weight 5. That matches `--kind denseedgehuddle,5` in the CLI, and both use `HuddleHyperparameters.WithLeading`. A kind with a different number of hyperparameters only needs its count. Old codes with extra segments no longer decode; the codes in the README and tests were converted. The decoded parameters and the random draws are unchanged, so the converted codes replay the same runs.

## Code editor page

Tweaking a code by hand means finding the right segment and writing hex. Option overrides on top of `--code` in the CLI were tried and reverted in favour of a separate, very simple page. `PengSim.Web` is an ASP.NET minimal API with one static HTML page and no build step for the front end. It listens on `http://localhost:5080`, because macOS uses port 5000 for AirPlay. `CodeEditor` uses `SimulationParametersCodec` directly: `/api/decode` turns a code into a `ParameterForm` and `/api/encode` turns edited fields back into a code after `Validate`, so the page applies exactly the codec's rules. Environment values are shown in their unit (hundredths are divided out) and rounded half away from zero when encoded, like the UI form. Step coefficients must be whole. `EnvironmentCoefficients` names each kind's coefficients for the page and says which are values. Hyperparameters are sent as a list of at most the kind's count, and the encoder fills missing ones from the kind's defaults with `HuddleHyperparameters.WithLeading`. `/api/schema` gives the page the kinds, their default hyperparameters, the distributions, and the environment kinds, so the page has no copy of these rules. The page re-encodes on every change and highlights changed segments. Nothing about the simulation, the code format or the random draws changed.

## Visible birds from the cells within sight

`CollectGroupEdgeTargets` used to check the distance to every bird on the map, so each searching bird cost work proportional to the population. It now collects the visible birds first. When the sight area, 3 · s · (s + 1) cells, is smaller than the population, it walks those cells with the new `IHexMap.GetCellsInRadius`. Otherwise it keeps walking all birds, which is cheaper then and avoids huge buffers for large sight ranges in a hyperparameter search. `GetCellsInRadius` and `CountCellsInRadius` follow the helpers on `feature/noah-penguins`, but build on the existing `GetRing`, so there is one ring walk. `CountCellsInRadius` returns a `long`, because radius 65535 does not fit an `int`. The buffer lives on the stack up to 1024 cells and is rented from `ArrayPool` beyond that, so penguins hold no extra memory. The visiting order changes, but target ties are broken by distance and coordinates, and the path search does not depend on it. A fingerprint of every position in 100 runs (kinds 2 to 11, two weathers, sight ranges 3 to 60, 200 and 1000 birds) was identical before and after, so existing codes replay the same runs. The measured gain is small, about 7 to 10 percent with 3000 birds and none with 500, because scoring the edge cells dominates the step, not finding the visible birds.

## One huddle kind

Kinds 2 to 11 were successive versions of the same rule, each adding one idea, and only the last one, kind 11, was still in use. The shared logic lived in the abstract `WellbeingPenguin`, with nine derived classes and a separate `LegacyHuddlePenguin` for kind 2. Changing the shared scoring for one kind meant either changing all of them or adding hooks to the parent. Now there are two kinds: 0 `CenterApproaching` and 1 `Huddle`. `HuddlePenguin` is the former `WellbeingPenguin` merged with kind 11's shelter and edge steps into one sealed class. Code only the removed kinds used went with them: the path search of kinds 3 and 4, the remembered target, the best local score in `ShelterContext`, the density radius, `ScoresTargetsFromTarget` (always true for kind 11), and the special case for kind 2's three hyperparameters. `PenguinKindExtensions` now derives everything from `HyperparameterCount`, and `HuddleHyperparameters.Default` is kind 11's (2, 1, 15, 4). The hyperparameter names live in `HuddleHyperparameters.Names`, which the CLI, the replay file and the web editor share. Kind 1 logged exactly the same penguin and environment rows as kind 11 in seven runs with west, south and no wind, sight ranges 3, 8 and 15, 300 to 1000 birds, and zero neighbor or wind weight. Codes for kinds 2 to 11 no longer decode; codes for kind 11 work as kind 1 when `B` is replaced by `1`. The tests for the removed kinds' differences were dropped or rewritten for kind 1, for example a lone distant bird now being a target while gathering.


## Shared shelter scores during planning

A target's full ring score depends on the frozen occupancy, weather and run weights. Planning now shares a concurrent dictionary keyed by axial position for that iteration. Concurrent misses may compute the same value, but all observers read the same stored score. Each observer changes its own slot from occupied to empty by subtracting twice its weighted contribution, including upwind cover. The leeward bonus remains observer-specific. Local choices still enforce the observer's sight limit, and settlement uses the new occupancy after movement. No cache is stored in the frames.

The remaining huddle rule ranks targets directly and returns only the next step. The edge option stays local to the decision, and all callers use the same hyperparameter defaults. Random draws and movement rules are unchanged. Six seeded comparisons across sight ranges 1, 3, 5, 6 and 15, with and without wind, produced identical penguin CSV rows before and after the change.

## Reusing movement planning buffers

Each huddle penguin clears its own candidate dictionary before each shelter search. It reuses the capacity while computing fresh observer-specific scores from the shared per-step shelter cache. Target selection and movement ranking stay inside the agent. Simulation reuses one preference array indexed by ID minus one. Parallel planning fills every slot before shuffled conflict resolution starts, avoiding a second copy into a dictionary. Each recorded step still owns a fresh position array. Random draws and their order are unchanged.

## Polar theme for the parameter editor

The local web editor uses a responsive layout with a bundled penguin illustration. Dark mode is the default and the theme button saves a light or dark preference in browser storage when available. Only the latest edit can update the displayed code, and copying stays disabled until the server validates the edit. This prevents copying a stale code while changing parameters. The API, parameter format and simulation rules are unchanged.

## Quarter-weight shelter on either side of the wind

Each ring now scores the upwind cell at full wind weight and its two immediate ring neighbors at one quarter each. This gives offset birds some shelter while a single directly upwind bird still gives positive net protection with both flanks open. Empty and off-map slots subtract their respective weights. The leeward comparison uses the same three positions on both sides. HexMap clips each position independently. A scale of 240 represents quarter weights exactly through ring five, including observer removal from shared scores. Random draws are unchanged, but existing windy huddle codes can produce different trajectories under this rule.

## Dimensionless weather factors

Wind strength W and cold strength K now default to 1 and must stay in [0, 2] at every step, including placement. The temperature input means cold severity. Only missing cover is scaled, so occupied cells still reward grouping at the same rate. Calm weather removes wind bonuses, penalties and directional behavior. The quarter-weight flanks, distance weighting and per-agent decisions remain intact.

WindSpeed and Temperature remain the parameter and API keys. The last two replay segments keep the existing hundredths encoding but represent factors. Replace old physical values with 0z64y0z64 for normal conditions. Old codes outside range are rejected and in-range values acquire the new meaning. The demo, CLI, web editor and terminal default to normal weather. CSV and Parquet use env_wind_strength and env_cold_strength to distinguish them from old measurements.

Evaluated factors are rounded to hundredths once per step. The integer score scale is 24000 for exact hundredths and quarter weights across five rings. Scores, cache entries and rankings use 64-bit integers to accommodate maximum weights. The shared target calculation removes both the observer's reward and the cancelled exposure penalty. No random draws changed.

The web editor's constant wind and cold sliders move in tenths, with 21 ticks from 0 to 2. The labels mark calm to storm and comfortable to extremely cold, with normal at 1. Numeric inputs retain hundredths so loading a code preserves finer values.

## Fixed five-ring influence and inverse-square weighting

Local forecasts, settlement, cached shelter scores and the leeward bonus now use all five rings around the evaluated cell for every sight range Z. The deciding bird excludes itself. Z still controls which birds and targets it can discover. Each occupied or exposed slot at hex distance d contributes its weight divided by d². A full ring contains 6d slots, so its total neighbor contribution now decreases in proportion to 1/d.

Field scores, cached target scores and accumulated wellbeing use double precision in simulation units. On each ring, the upwind cell contributes +1 when occupied or −W when exposed, including off-map cells. Each flank contributes a quarter of its own value. The wind term is their weighted sum times Y/d², and is zero in calm weather. Rounding can affect close decisions and accumulate over long runs. Existing huddle codes can produce different scores and movements with the new rule. Replays remain deterministic and the random draw order is unchanged.

## 2026-12-16 — Simple rewrite of the simulation core

Over time the simulation core had grown layer by layer, so it was rewritten from scratch in a simpler form with many comments, without changing a single result. Before the rewrite, `SimulationGoldenMasterTests` recorded SHA-256 hashes of nine runs: all frames' positions plus every penguin's logged state after every step, for both kinds, all three distributions, changing wind, cold and wind direction, sight ranges 1 to 15, and zero weights. Together they reach every planning stage. The hashes were recorded with the five-ring, inverse-square scoring above, before the rewrite was applied on top of it. The rewritten code reproduces all nine hashes, so the random draw sequence is unchanged and existing codes replay the same runs.

- `IPenguin` now has three plain hooks that the simulation calls for every penguin: `PrepareStep(Random)` in ID order, `GetDesiredMoves(StepState)` in parallel, and `Settle(StepState)` in parallel after all moves. `Penguin` gives empty defaults, so `IPreparedPenguin`, `IWellbeingPenguin` and the type filtering in `Simulation` are gone.
- `StepState` is one snapshot of map, positions, occupancy and weather. It replaces passing `ISimulationStep`, a live occupancy set that `Simulation` mutated after planning, the `ShelterContext`, and the separately passed target cache. The shared per-step cache of full field scores now lives in `StepState.FieldScores`.
- Penguins return a ranked `IReadOnlyList<PenguinPosition>` that contains their current cell, instead of the seven-slot `DesiredMoves` tuple.
- `HuddleScoring.FieldScore` takes an optional `without` cell, which covers the own cell, a neighbor and a shelter target with one function. `FieldScoreWithout` is the cached form for shelter targets: the full score minus the bird's own share, which equals a fresh score without the bird.
- `HuddlePenguin.RankMoves` reads as the numbered decision list from the class summary. Stack buffers and the rented visible-bird buffer were replaced by small lists and LINQ.
- `PhysicalCoreCount` was removed. Planning leaves two logical cores free via `Environment.ProcessorCount - 2`; the degree of parallelism never affects results.

With 3000 birds for 200 steps the rewrite takes 1.3 to 1.6 s against 1.3 s before; the small extra allocations cost little.

## 2026-12-16 — Four-step huddle code and short comments

`HuddlePenguin.RankMoves` now shows the four decisions directly: rate the nearby fields (`RateNearbyFields`), look into the distance for a better field (`FindBetterField`), walk along the huddle edge (`FindEdgeStep`), or take a random step. Each is a short named method, and the edge step is computed before the distant search because it makes the search pickier. Comments in the rewritten core are cut to one or two sentence summaries. The golden-master hashes are unchanged.

## 2026-12-18 — Normalize integer huddle weights

Neighbor weight X and wind weight Y now specify a ratio. Field scoring uses X/(X+Y) and Y/(X+Y) in every ring, including the cached subtraction of an observer. The leeward bonus uses the same wind share as the field score. Both shares are zero when both weights are zero. `NormalizeWeights()` computes both shares before the ring loop. This gives proportional integer inputs the same floating-point operands, including in calm weather. The parameter code still stores the two original integers.

Scores and accumulated wellbeing use the new scale. The nine reference scenarios had identical positions at every step before and after the change. Six huddle scenarios needed new full-state hashes because their recorded scores changed. The random draws and seed handling are unchanged. Strict floating-point comparisons can still resolve a near tie differently from an older build.

## 2026-12-20 — Final penguin replaces the huddle penguin

Kind 1 is now `PenguinKind.Final`, built by `FinalPenguin`. `HuddlePenguin` and `HuddleScoring` were removed so the new rule is written step by step in one class without depending on the old scoring code. `FinalPenguin` carries its own field score (five rings, 1/d², upwind slot 1 and flanks 0.25), its own neighbor helpers, and the crowd test (at least 8 occupied cells within radius 2). The CLI, the demo preset, the README examples and the tests use `final` instead of `huddle`; parameter codes are unchanged because the kind number stays 1.

`StepState.FieldScores` was removed because only `HuddleScoring.FieldScoreWithout` used it. `WellbeingTests` was removed because it tested `HuddleScoring` and the old decision rules directly. `PlanningStage.NotPlanned` is now `Stay`. Kind 1 behaves differently, so runs replayed from existing kind-1 codes change. The golden-master test was first removed because the kind-1 hashes no longer matched, and later restored with new hashes (see below). The random draws per step are unchanged: one shuffle of the six directions per penguin and the shuffled move order.

## 2026-12-20 — Final penguin: only reachable fields count as better fields

A gap enclosed by a closed huddle was the best visible field for many penguins in sight. They all chose it in `FindBetterField`, could not get closer, and stood still in the shelter stage. `FinalPenguin.ReachableFreeFields` now runs a breadth-first search from the penguin over free fields within its sight range, and `FindBetterField` only rates candidates that the search reached. The random draws are unchanged.

With 3000 penguins for 2000 steps (code `3Cy3Cy3CyBB8y0y1z2z1zFz4y2Ay7D0y0z6978y0z64y0z64`), the run takes about 16.3 s instead of 14.5 s, and the number of penguins in the shelter stage at the last step falls from 162 to 48.

## 2026-12-20 — Final penguin: tests, comments and README before the merge

The wellbeing of the final penguin fades: before each decision it is multiplied by 0.5^(1/5), so a score counts half after five steps, and after the step the score of the new cell is added. The forecast test is 0.5^(1/5) × WB + H × F > 0. `acc_field_score` keeps the plain sum of all scores, and the log writes `wellbeing`, `acc_field_score`, `field_score` and `planning_stage`. Stage 2 has two paths: in a crowd only fields that keep the penguin warm count as better fields, outside one any reachable field does.

`SimulationGoldenMasterTests` is back with new hashes for the seven `final_*` scenarios; the two center scenarios kept theirs. The hashes were identical over two runs, and together the scenarios still reach all five planning stages. `HuddleTests` became `FinalPenguinTests`, which keeps the group-formation replay test and adds tests through the public penguin interface only: the field score for empty and full rings and for each upwind slot, the fading wellbeing against the accumulated score, and one scenario per planning stage. No simulation logic changed. `FifthSqrt` was renamed `WellbeingDecay`, and the comments of `FinalPenguin`, `PlanningStage` and `HuddleHyperparameters` describe the final rule. The README section "Final penguin equations" replaces the old huddle equations, and `src/Doc/wellbeing.png` is no longer shown there because it still showed the old rule (1/d, the leeward bonus, edge contact).
