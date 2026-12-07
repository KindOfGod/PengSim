# Stability of huddle interiors and rims

The original policy and experimental shelter-search policy were compared on seeds 101–105 under the same field preset. A bird's exact normalized ID and cell were checked at placement across policies. Each run has 3,160 penguins, 120 simulated minutes and a population snapshot at every minute.

## What was measured

- At each origin minute beginning at 30, classify a bird by its local geometry. An enclosed bird has six occupied neighboring cells. A dense exterior bird has three to five neighbors and borders a vacant cell reachable from outside the occupied area by a path of vacant hexes. A flood-fill on the axial hex grid distinguishes exterior air from enclosed empty pockets. A dense bird beside a vacant pocket can have fewer than six neighbors while remaining away from the exterior.
- For each class, count whole-cell moves in the next minute. Count directed focal bird–neighbor ID pairs adjacent at their origin. Report both the proportion adjacent again after 1, 5 or 15 minutes and the proportion adjacent in every recorded frame up to that endpoint. Origins end at minute 120 minus the lag. The first proportion permits separation and reunion. In the deployed sequential update, two positions can change between snapshots.
- For each nonoverlapping 15-minute window starting at 30, 45, 60, 75, 90 or 105, track connected components of dense birds (at least three neighbors). Track every starting component of at least ten birds. At the endpoint match by shared bird IDs, requiring a unique best match in both directions and a Jaccard similarity of at least 0.5. Jaccard is the number of shared IDs divided by the number present in either component. Report centroid displacement for matched groups and separately for the IDs common to the endpoints. Successful matches favor groups with persistent membership.

The independent unit is a seeded run. Means and ranges over five seeds describe this matched setting. Birds, neighbor pairs and time windows within a run are dependent. Changes in group size are part of the treatment and affect the proportion classified as enclosed. A locally enclosed bird may be close to the group boundary. Strength of contact, subcell motion and field-defined huddle identity are unavailable in these logs.

## Reproduce

Run the following beside `analyze_dynamics.py` and `huddle_stability.py` with NumPy installed. Set the three executable paths to the .NET host, the original field-case DLL and the experimental shelter-search DLL built with the accompanying preview builder.

```powershell
python stability_replicates.py --baseline-dll "$baseline" --guarded-dll "$candidate" --dotnet "$runtime" --raw stability-raw --out .
```

`local-stability-by-seed.csv` contains all numerators and denominators by seed, arm, class and lag. `group-tracking-by-seed.csv` contains the starting group and best match for every eligible interval. Cells in `group_centroid_cells` and `shared_id_centroid_cells` are empty for unsuccessful matches. One cell spacing is 0.40 m in this model.
