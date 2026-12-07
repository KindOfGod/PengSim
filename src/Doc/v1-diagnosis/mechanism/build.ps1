param([Parameter(Mandatory)] [string]$RepoRoot,
      [string]$DotnetRoot = $(if (Get-Command dotnet -ErrorAction SilentlyContinue) {Split-Path (Get-Command dotnet).Source} else {Join-Path $env:LOCALAPPDATA 'PengSim/dotnet-10'}),
      [string]$BuildDirectory = (Join-Path $PSScriptRoot 'compiled'))
$ErrorActionPreference = 'Stop'
$src = (Resolve-Path (Join-Path $RepoRoot 'src/PengSim.BL')).Path
$sdk = Get-ChildItem (Join-Path $DotnetRoot 'sdk') -Directory -Filter '10.*' | Sort-Object Name -Descending | Select-Object -First 1
$ref = Get-ChildItem (Join-Path $DotnetRoot 'packs/Microsoft.NETCore.App.Ref') -Directory -Filter '10.*' | Sort-Object Name -Descending | Select-Object -First 1
$global = Get-Item (Join-Path $src 'obj/Release/net10.0/PengSim.BL.GlobalUsings.g.cs')
$base = [IO.File]::ReadAllText((Join-Path $src 'Model/Penguins/ThermalMovement.cs'))
function ReplaceOnce([string]$a,[string]$b) {
    if ([regex]::Matches($script:base,[regex]::Escape($a)).Count -ne 1) {throw "Unmatched baseline: $a"}
    $script:base = $script:base.Replace($a,$b)
}
ReplaceOnce 'if (LocallyUniform(options))' 'if ((!global::Probe.GateDemand || global::Probe.ShelterOutranksStaying) &&
            (LocallyUniform(options) || (global::Probe.LooseApproach && options[0].Site.NeighborCount <= global::Probe.LooseThreshold)))'
ReplaceOnce "        return count;" '        if (global::Probe.GateDemand)
        {
            // A thermally ideal site, used only to estimate an upper bound on the benefit of seeking shelter.
            var protectedSite = ThermalBalance.Site(weather, 6, true);
            var forecast = ThermalBalance.Forecast(body, protectedSite, moves: true, horizon);
            var bound = new Option(current,-1,true,protectedSite,forecast.IsAffordable,
                forecast.SurvivedHorizon,forecast.CoreError,forecast.EnergyJoules);
            var stay = options[0];
            global::Probe.ShelterOutranksStaying = bound.CompareCost(stay) < 0;
            if (global::Probe.MinimumPayoff && bound.Affordable == stay.Affordable &&
                bound.Survives == stay.Survives && bound.CoreError == stay.CoreError)
            {
                var requiredJoules = 0.9 * body.MassKg * horizon * ThermalBalance.TickSeconds;
                global::Probe.ShelterOutranksStaying = stay.EnergyJoules - bound.EnergyJoules > requiredJoules;
            }
        }
        return count;'
ReplaceOnce 'return NearestFree(options, free, options[ideal].Direction, random);' 'var detour = NearestFree(options, free, options[ideal].Direction, random);
        if (global::Probe.Retain && options[detour].CompareCost(options[0]) >= 0) return 0;
        return detour;'
$build = $BuildDirectory
[IO.Directory]::CreateDirectory($build) | Out-Null
$movement = Join-Path $build 'ThermalMovement.cs'
$binary = Join-Path $build 'FieldProbe.dll'
[IO.File]::WriteAllText($movement,$base)
$excluded = @('ThermalMovement.cs','SimulationModule.cs','ParquetSimulationLogger.cs','LoggerFactory.cs')
$sources = @(Get-ChildItem $src -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' -and $_.Name -notin $excluded } | Select-Object -ExpandProperty FullName)
$response = @('-nologo','-t:exe','-nullable:enable','-langversion:preview','-optimize+',('-out:"' + $binary + '"'))
$response += Get-ChildItem (Join-Path $ref.FullName 'ref/net10.0/*.dll') | ForEach-Object {'-r:"'+$_.FullName+'"'}
$response += ($sources + @($global.FullName,$movement,(Join-Path $PSScriptRoot 'FieldProbe.cs'))) | ForEach-Object {'"'+$_+'"'}
$rsp = Join-Path $build 'compile.rsp'
[IO.File]::WriteAllLines($rsp,$response)
& (Join-Path $DotnetRoot 'dotnet.exe') (Join-Path $sdk.FullName 'Roslyn/bincore/csc.dll') ('@'+$rsp)
if ($LASTEXITCODE -ne 0){throw 'Compilation failed'}
Copy-Item (Join-Path $RepoRoot 'src/PengSim.UI/bin/Release/net10.0/PengSim.UI.runtimeconfig.json') (Join-Path $build 'FieldProbe.runtimeconfig.json') -Force
