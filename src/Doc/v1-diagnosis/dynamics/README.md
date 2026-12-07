# PengSim movement and duration diagnostics

These scripts run the existing `--thermal --ancel-2008` implementation from its DLL. The raw traces are regenerated locally. The compact CSV files retain results per seed.

## Reproduce

Use Python with NumPy for analysis and Matplotlib for the figure. The reference run used Python 3.14.7, NumPy 2.5.4 and Matplotlib 3.11.2. Run the following in the directory containing these scripts. Set `$viewer` to an absolute path to the field-case DLL and `$runtime` to the .NET executable.

```powershell
python run_dynamics.py --viewer "$viewer" --dotnet "$runtime" --output raw --hours 2 24 168 --workers 2
python analyze_dynamics.py --logs raw --out . --week
python random_heading.py --logs raw --output random-heading.csv
python plot_dynamics.py one-week.csv coarsening.png
```

Binary SHA-256 digests for the analyzed build:

```text
PengSim.BL.dll  42BD1D609EC7A179B4B8FDE1ED2DECFBD7416A004F0CE6E8F85D8F4E0CA6118F
PengSim.UI.dll  385C0A6CEFC8912E5A6BF4D8DE5C4ED53C64BEC60CAFACBDAA93E7ECEE031FB9
```

## Units and comparisons

All cases use 3,160 birds and seeds 41–45. The side-90 initial footprint is identical up to translation. The surrounding empty margin is one ring larger than the maximum number of moves in the run. Wall effects are therefore excluded throughout each run. All three durations keep the same constant weather. `analyze_dynamics.py` compares the short runs' overlapping per-ID positions and body states, verifies the reported number of moves, and recomputes neighbor counts from the coordinates.

- **minute-traces.csv** summarizes all 120 one-minute ticks. A reversal requires two consecutive moving minutes ending on the original cell. The expected reversal count under shuffled directions uses each individual's original moving minutes and original multiset of nonzero directions. Conditional on two successive moving minutes, the expected reversal probability for a bird is the sum of `n[d] × n[opposite(d)]` over directions, divided by `m × (m − 1)`, where `m` is its total number of moves. A reversal involving rule 2 may involve it on either step. Logged forecasts describe the selected candidate.
- **moves-by-neighbors.csv** reports executed moves against the number of direct contacts at the end of the preceding minute. Other penguins can move first within the next minute. Contact recurrence in the traces compares adjacent ID pairs between times t and t+lag, with t starting at minute 30. A pair may leave and return between observations.
- **random-heading.csv** holds 20 random-heading realizations conditional on each of five placements and individual move schedules. Each minute reshuffles the birds scheduled to move and draws a free adjacent cell for each. If fully surrounded, the bird stays. Each realized null preserves exclusion at all times. The replicate counts are conditional simulations within five independent initial seeds. It is a spatial reference. Energy is unmeasured in this null.
- **one-day.csv**, **one-week.csv** and **coarsening.png** trace group structure every two simulated hours. A dense group connects adjacent birds that each have at least three occupied neighbors. A touching group connects adjacent birds regardless of neighbor count. Reported maxima over sampled frames can miss larger groups between samples. These experimental choices omit seasonal weather variation and the field observers’ posture criteria.
