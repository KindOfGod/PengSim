# Windows / .NET 10. Run a Release build of PengSim.UI in RepoRoot first.
# Output is CSV on stdout. All code modifications are confined to a temporary directory.
param(
    [Parameter(Mandatory = $true)] [string]$RepoRoot,
    [string]$DotnetRoot = $(if (Get-Command dotnet -ErrorAction SilentlyContinue) {
        Split-Path (Get-Command dotnet).Source
    } else {
        Join-Path $env:LOCALAPPDATA 'PengSim/dotnet-10'
    })
)

$ErrorActionPreference = 'Stop'
$src = (Resolve-Path (Join-Path $RepoRoot 'src/PengSim.BL')).Path
$dotnetRootPath = (Resolve-Path -LiteralPath $DotnetRoot).Path
$dotnet = Join-Path $dotnetRootPath 'dotnet.exe'
$sdk = Get-ChildItem (Join-Path $dotnetRootPath 'sdk') -Directory -Filter '10.*' |
    Sort-Object { [version]($_.Name -split '-')[0] } -Descending | Select-Object -First 1
$referencePack = Get-ChildItem (Join-Path $dotnetRootPath 'packs/Microsoft.NETCore.App.Ref') -Directory -Filter '10.*' |
    Sort-Object { [version]($_.Name -split '-')[0] } -Descending | Select-Object -First 1
if (!$sdk -or !$referencePack) { throw 'A .NET 10 SDK and reference pack are required.' }
$globalUsings = (Resolve-Path (Join-Path $src 'obj/Release/net10.0/PengSim.BL.GlobalUsings.g.cs')).Path
$runtimeConfig = (Resolve-Path (Join-Path $RepoRoot 'src/PengSim.UI/bin/Release/net10.0/PengSim.UI.runtimeconfig.json')).Path
$work = Join-Path ([IO.Path]::GetTempPath()) ('edge-ablate-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($work) | Out-Null
$movementPath = Join-Path $work 'ThermalMovement.cs'
$probePath = Join-Path $work 'EdgeProbe.cs'
$binaryPath = Join-Path $work 'EdgeProbe.dll'
$configPath = Join-Path $work 'EdgeProbe.runtimeconfig.json'
$responsePath = Join-Path $work 'compile.rsp'

try {
    # Every variant draws the original detour first, including its random tie-break.
    # Future random draws may still differ as soon as the agents' states diverge.
    $movement = [IO.File]::ReadAllText((Join-Path $src 'Model/Penguins/ThermalMovement.cs'))
    $original = 'return NearestFree(options, free, options[ideal].Direction, random);'
    if ([regex]::Matches($movement, [regex]::Escape($original)).Count -ne 1) {
        throw 'Expected exactly one occurrence of the blocked-ideal fallback in ThermalMovement.cs.'
    }
    $replacement = @'
var detour = NearestFree(options, free, options[ideal].Direction, random);
        if (global::EdgeProbe.Mode == global::DetourMode.StayWhenBlocked)
            return 0;
        if (global::EdgeProbe.Mode == global::DetourMode.OnlyWhenImproved &&
            options[detour].CompareCost(options[0]) >= 0)
            return 0;
        return detour;
'@
    [IO.File]::WriteAllText($movementPath, $movement.Replace($original, $replacement))

    [IO.File]::WriteAllText($probePath, @'
using PengSim.BL;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

internal enum DetourMode { Original = 0, StayWhenBlocked = 1, OnlyWhenImproved = 2 }

internal static class EdgeProbe
{
    private const ushort PlacementSide = 16;
    private const ushort Population = 96;
    private const int Steps = 120;
    private const int WindSpeed = 5;
    internal static DetourMode Mode { get; private set; }

    private sealed class SilentLogFactory : ISimulationLoggerFactory
    {
        public ISimulationLogger Create(LoggingKind kind, IReadOnlyList<string> columns)
            => new NullSimulationLogger();
    }

    public static void Main()
    {
        Console.WriteLine("mode,seed,side,wind_from_deg,wind_ms,initial_fingerprint," +
            "initial_outer3_of_original_domain,final_at_or_beyond_original_outer3,final_on_original_edge," +
            "final_outside_original_domain,final_outer3_of_actual_domain,peak_radius,centroid_dx_cells," +
            "final_dense_birds,moves");
        foreach (var mode in new[] { DetourMode.StayWhenBlocked, DetourMode.Original, DetourMode.OnlyWhenImproved })
        {
            Mode = mode;
            foreach (ushort seed in new ushort[] { 41, 42, 43, 44, 45 })
                foreach (ushort worldSide in new ushort[] { 16, 96 })
                    foreach (int windFrom in new[] { 90, 270 })
                        Run(seed, worldSide, windFrom);
        }
    }

    private static void Run(ushort seed, ushort worldSide, int windFrom)
    {
        var margin = checked((ushort)(worldSide - PlacementSide));
        var settings = new SimulationParameters
        {
            SideA = worldSide, SideB = worldSide, SideC = worldSide, InitialMargin = margin,
            PenguinPopulation = Population, Seed = seed, SimulatedSteps = Steps,
            PenguinDistribution = PenguinDistribution.Uniform, PenguinKind = PenguinKind.Thermal,
            WindDirection = new ConstantFunction(100 * windFrom), WindSpeed = new ConstantFunction(100 * WindSpeed),
            Temperature = new ConstantFunction(-2500), ThermalRules = new ThermalRuleSettings(Horizon: 5)
        };
        using var engine = new SimulationEngine(new SimulationParametersCodec(new EnvironmentFunctionFactory()),
            new PenguinFactory(), new PenguinDistributionFactory(), new SilentLogFactory());
        engine.CreateSimulation(settings, LoggingKind.None, 1);
        engine.Exec();

        var frames = engine.Iterations;
        var initial = frames[0].Positions;
        var final = frames[Steps].Positions;
        var fingerprint = VerifyPlacement(initial, seed, margin);
        int originalEdge = PlacementSide - 1;
        int center = worldSide - 1;

        int Radius(PenguinPosition p) =>
            Math.Max(Math.Max(Math.Abs(p.Q - center), Math.Abs(p.R - center)), Math.Abs(p.Q - p.R));
        static double East(PenguinPosition p) => p.Q - p.R / 2.0;
        int peakRadius = 0;
        long moves = 0;
        for (int tick = 0; tick <= Steps; tick++)
        {
            var positions = frames[tick].Positions;
            for (int id = 0; id < Population; id++)
            {
                peakRadius = Math.Max(peakRadius, Radius(positions[id]));
                if (tick > 0 && positions[id] != frames[tick - 1].Positions[id]) moves++;
            }
        }

        var occupied = final.ToHashSet();
        bool IsDense(PenguinPosition position)
        {
            Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
            int count = frames[Steps].Map.GetNeighbors(position, neighbors);
            int otherBirds = 0;
            foreach (var neighbor in neighbors[..count])
                if (occupied.Contains(neighbor)) otherBirds++;
            return otherBirds >= 3;
        }
        int dense = final.Count(IsDense);
        double displacement = final.Average(East) - initial.Average(East);
        var row = FormattableString.Invariant($"{(int)Mode},{seed},{worldSide},{windFrom},{WindSpeed},{fingerprint},{initial.Count(p => Radius(p) >= originalEdge - 2)},{final.Count(p => Radius(p) >= originalEdge - 2)},{final.Count(p => Radius(p) == originalEdge)},{final.Count(p => Radius(p) > originalEdge)},{final.Count(p => Radius(p) >= worldSide - 3)},{peakRadius},{displacement:F4},{dense},{moves}");
        Console.WriteLine(row);
    }

    // Independent check: draw again on the original map, check every ID's translated position,
    // and record a compact fingerprint of the original coordinates alongside the metrics.
    private static long VerifyPlacement(IReadOnlyList<PenguinPosition> positions, ushort seed, ushort margin)
    {
        var inner = new HexMap(PlacementSide, PlacementSide, PlacementSide);
        var replay = new Random(seed);
        var seen = new HashSet<PenguinPosition>();
        long fingerprint = 0;
        for (int id = 0; id < positions.Count; id++)
        {
            PenguinPosition draw;
            do { draw = inner.GetRandomPosition(replay); } while (!seen.Add(draw));
            if (positions[id].Q != draw.Q + margin || positions[id].R != draw.R + margin)
                throw new InvalidOperationException($"Frame zero differs for penguin {id + 1}.");
            fingerprint += (id + 1) * (long)(draw.Q + 37 * draw.R);
        }
        return fingerprint;
    }
}
'@)

    # Compile the real BL sources with just the alternative selection above.
    # The DI wiring and file-backed loggers need external packages and are unused by the experiment.
    $response = @('-nologo', '-t:exe', '-nullable:enable', '-langversion:preview', '-optimize+', ('-out:"' + $binaryPath + '"'))
    $response += Get-ChildItem (Join-Path $referencePack.FullName 'ref/net10.0/*.dll') |
        ForEach-Object { '-r:"' + $_.FullName + '"' }
    $excluded = @('ThermalMovement.cs', 'SimulationModule.cs', 'ParquetSimulationLogger.cs', 'LoggerFactory.cs')
    $response += Get-ChildItem -LiteralPath $src -Recurse -Filter *.cs |
        Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' -and $_.Name -notin $excluded } |
        ForEach-Object { '"' + $_.FullName + '"' }
    $response += @($globalUsings, $movementPath, $probePath) | ForEach-Object { '"' + $_ + '"' }
    [IO.File]::WriteAllLines($responsePath, $response)
    & $dotnet (Join-Path $sdk.FullName 'Roslyn/bincore/csc.dll') ('@' + $responsePath)
    if ($LASTEXITCODE -ne 0) { throw "Probe compilation failed (exit $LASTEXITCODE)." }
    Copy-Item -LiteralPath $runtimeConfig -Destination $configPath
    & $dotnet $binaryPath
    if ($LASTEXITCODE -ne 0) { throw "Probe failed (exit $LASTEXITCODE)." }
}
finally {
    foreach ($path in @($movementPath, $probePath, $binaryPath, $configPath, $responsePath)) {
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    }
    [IO.Directory]::Delete($work)
}
