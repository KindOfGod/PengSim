# Generate the eight scenarios at five paired seeds. Each run has its own output folder.
param(
    [Parameter(Mandatory)] [string]$ViewerDll,
    [Parameter(Mandatory)] [string]$OutputDirectory,
    [string]$Dotnet = 'dotnet'
)
$ErrorActionPreference = 'Stop'
$viewer = (Resolve-Path -LiteralPath $ViewerDll).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$culture = [Globalization.CultureInfo]::InvariantCulture

# Weather coefficients in the parameter codec use hundredths and signed hexadecimal.
function Get-ConstantSegment([int]$hundredths) {
    if ($hundredths -eq 0) { return '0' }
    $magnitude = [math]::Abs($hundredths).ToString('X', $culture)
    if ($hundredths -lt 0) { return "0zn$magnitude" }
    return "0z$magnitude"
}

$scenarios = @(
    [pscustomobject]@{arm='small_w';              side=16;  margin=0;   birds=96;   temp=-2500; wind=500; from=270}
    [pscustomobject]@{arm='large_w';              side=90;  margin=0;   birds=3160; temp=-2500; wind=500; from=270}
    [pscustomobject]@{arm='field_wall';           side=90;  margin=0;   birds=3160; temp=-1860; wind=710; from=150}
    [pscustomobject]@{arm='field_calm';           side=90;  margin=0;   birds=3160; temp=-1860; wind=0;   from=150}
    [pscustomobject]@{arm='field_reverse';        side=90;  margin=0;   birds=3160; temp=-1860; wind=710; from=330}
    [pscustomobject]@{arm='field_padded';         side=211; margin=121; birds=3160; temp=-1860; wind=710; from=150}
    [pscustomobject]@{arm='field_padded_calm';    side=211; margin=121; birds=3160; temp=-1860; wind=0;   from=150}
    [pscustomobject]@{arm='field_padded_reverse'; side=211; margin=121; birds=3160; temp=-1860; wind=710; from=330}
)
foreach ($case in $scenarios) {
    $side = $case.side.ToString('X', $culture)
    $prefix = @($side, $side, $side, $case.birds.ToString('X', $culture), '0', '1')
    $suffix = @('78', (Get-ConstantSegment ($case.from * 100)), (Get-ConstantSegment $case.wind),
        (Get-ConstantSegment $case.temp), '5z1Ez5z1')
    if ($case.margin) { $suffix += $case.margin.ToString('X', $culture) }
    foreach ($seed in 41..45) {
        $folder = Join-Path (Join-Path $output $case.arm) $seed
        if (Test-Path -LiteralPath $folder) {
            throw "Run folder already exists. Choose a new output directory: $folder"
        }
        [IO.Directory]::CreateDirectory($folder) | Out-Null
        $expectedCode = ($prefix + $seed.ToString('X', $culture) + $suffix) -join 'y'
        $temperature = ($case.temp / 100).ToString($culture)
        $speed = ($case.wind / 100).ToString($culture)
        $options = @('--thermal', '--seed', $seed, '--steps', '120', '--horizon', '5',
            '--side', $case.side, '--margin', $case.margin, '--penguins', $case.birds,
            '--temperature', $temperature, '--wind', $speed, '--direction', $case.from,
            '--headless', '--csv', '--log-interval', '15')
        Push-Location -LiteralPath $folder
        try {
            $summary = & $Dotnet $viewer @options
            if ($LASTEXITCODE -ne 0 -or $summary -notcontains "Simulation code: $expectedCode" -or
                $summary -notcontains "Steps: 120/120 | Penguins: $($case.birds) | Seed: $seed") {
                throw "Replay failed for $($case.arm), seed $seed"
            }
            [IO.File]::WriteAllLines((Join-Path $folder 'summary.txt'), [string[]]$summary)
            Write-Output "$($case.arm)  seed $seed"
        } finally {
            Pop-Location
        }
    }
}
