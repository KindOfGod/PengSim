# Thermal movement experiments

These are diagnostic interventions. The tested starting point is the PengSim checkout with the Ancel 2008 preset and placement margin. Compilation uses the actual BL sources, the project’s generated global usings and the installed .NET 10 reference pack. The file logger and dependency-injection module are omitted. Each seed and treatment runs in a separate process. Only two branches of movement selection and a thermal comparison in candidate evaluation change. The heat budget, movement order, occupancy updates and random generator come from PengSim.

## What changed

| Mode in the CSV | Rule |
|---|---|
| original | The production rule, including the forced detour and the crowd-direction rule only when all local sites have identical conditions. |
| retain | A blocked ideal still triggers the usual detour calculation and tie draw. The bird executes that detour only if it outranks staying. |
| loose1, loose2, loose3 | The existing crowd-direction rule can also activate when the bird currently touches at most 1, 2 or 3 neighbors, respectively. All other rules are unchanged. |
| loose2retain | Both the two-neighbor social trigger and the conditional detour. |
| loose2demand | The two-neighbor trigger, with all crowd-following additionally gated on a plausible thermal benefit. Estimate the same five-minute forecast for an ideal six-neighbor sheltered site reached with one step. Allow crowd-following only if that forecast ranks higher than staying by the existing affordability, survival, core-temperature and reserve-energy ordering. The ideal site is a theoretical bound. Its location is never supplied to a bird. |
| loose2demandpayoff | On affordability, survival and core-error ties, require the projected energy saving from shelter to exceed 0.9 W/kg × current mass × horizon in seconds. This proposed threshold corresponds to three quarters of the model's 1.2 W/kg minimum metabolic rate and is a sensitivity demonstration. |

Each treatment consumes the existing seeded tie draws whenever the corresponding production branch needs one. Different choices naturally lead to later differences in both configurations and random draws. One simulation seed is one replicate.

## Experiments and measurements

All runs have 3,160 birds, a side-90 initial footprint and five-minute forecasts. The default margin is 121 rings and the reference weather is −18.6 °C, 7.1 m/s from 150°. Development seeds are 41–45 and new evaluation seeds are 101–105. The evaluation seeds are internal replication. Empirical validation would require independent observations.

| Case in the CSV | Conditions |
|---|---|
| uniform | Development seeds, uniform placement. |
| cluster | Production cluster placement with all 3,160 sites filled in order of distance from the center. All seeds have the same initial positions here. |
| long, safelong | Long follow-up to 720 minutes. The safelong case has a 721-ring margin so that no wall contact is geometrically possible. |
| field, original | Reference weather, using evaluation and development seeds respectively. |
| warm | +10 °C and no wind, a synthetic diagnostic outside the observed 2008 incubation weather. |
| mild, cold | −7.7 and −31.1 °C respectively, both with reference wind. These are Ancel’s observed incubation temperature endpoints, applied here as separate constant-weather scenarios. |
| switch | Reference weather for minutes 1–120, then +10 °C and zero wind for minutes 121–240. This is a stress test of group dissolution. |
| pilotfield, pilotmild, pilotcold | Independent exploratory seeds 201–205 at −18.6, −7.7 and −31.1 °C, all at 7.1 m/s from 150°. Compare any positive energy benefit with the 0.9 W/kg requirement. |

Each bird with three or more direct neighbors is counted as dense; its connected component includes only other dense birds. The largest touching group is an upper bound using every occupied cell. Size-50 counts are supplied only as a transparent sensitivity diagnostic. Time-mean protection is each bird’s reported reduction in positive dry heat loss at reference core, averaged across every bird and every settled minute up to the snapshot. It is not net energy saving. Energy spent is the initial 60 MJ minus mean remaining reserve. “Largest120 members retained” is the maximum number of members of the minute-120 largest dense component found together in any subsequent dense component, irrespective of label. A zero before minute 120 means the reference cohort has not been defined. Each row has a SHA-256 digest of normalized frame-zero coordinates in ID order. The three-temperature audit additionally hashes the entire sequence of positions.

## Reproduce

Use PowerShell 7, a .NET 10 SDK and Python 3.10 or later. Build the target checkout in Release first. Use a fresh output directory and pass the SDK directory via `-DotnetRoot` if needed.

```powershell
& ./run-probe.ps1 -RepoRoot C:/path/to/PengSim -OutputDirectory C:/temp/pengsim-probe
python ./summarize.py C:/temp/pengsim-probe C:/temp/pengsim-probe/measurements.csv
```

The script generates 135 treatment/seed runs and all per-run tables. The summary checks initial per-ID placements, both endpoints and the exact trajectory equivalence test. The three-temperature SHA is over ID-ordered, little-endian pairs of two-byte axial coordinates from all 121 frames. A constant translation removes the initial margin from stored positions. Results can be compared byte-for-byte on the same runtime.
