# From PowerShell 7. Build PengSim.BL in Release and build the field viewer first.
param(
    [Parameter(Mandatory)] [string]$RepoRoot,
    [Parameter(Mandatory)] [string]$OutputDirectory,
    [string]$DotnetRoot = $(if (Get-Command dotnet -ErrorAction SilentlyContinue) {Split-Path (Get-Command dotnet).Source} else {Join-Path $env:LOCALAPPDATA 'PengSim/dotnet-10'})
)
$ErrorActionPreference='Stop'
$out=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if ((Test-Path -LiteralPath $out) -and (Get-ChildItem -LiteralPath $out -Force | Select-Object -First 1)) {
    throw 'Select a new or empty output directory.'
}
$build=Join-Path $out 'compiled'
& (Join-Path $PSScriptRoot 'build.ps1') -RepoRoot $RepoRoot -DotnetRoot $DotnetRoot -BuildDirectory $build
$app=Join-Path $build 'FieldProbe.dll'
$sdk=Join-Path $DotnetRoot 'dotnet.exe'
& $sdk $app balance | Set-Content (Join-Path $out 'balance.csv')
if ($LASTEXITCODE) {throw 'Failed to evaluate the reference body.'}

function RunCase([string]$Mode,[string]$Case,[int[]]$Seeds,[int]$Ticks=120,[int]$Margin=121,[double]$Temperature=-18.6,[double]$Wind=7.1) {
    $distribution=if($Case -eq 'cluster'){'cluster'}else{'uniform'}
    foreach($seed in $Seeds){
        $name="$Mode-$Case-$seed"
        $arguments=@($app,$Mode,$distribution,"$seed","$Ticks","$Margin",
            $Temperature.ToString([cultureinfo]::InvariantCulture),$Wind.ToString([cultureinfo]::InvariantCulture))
        if($Case -eq 'switch'){$arguments+='switch'}
        $hashCase=$Mode -eq 'loose2demand' -and $Case -in 'field','mild','cold'
        if($hashCase){
            $arguments+='hash'
            & $sdk @arguments 2> (Join-Path $out "trajectory-$Case-$seed.txt") | Set-Content (Join-Path $out "$name.csv")
        }else{
            & $sdk @arguments | Set-Content (Join-Path $out "$name.csv")
        }
        if ($LASTEXITCODE) {throw "Probe failed: $name"}
        Write-Output $name
    }
}
$development=41..45
$heldOut=101..105
RunCase original uniform $development 720
RunCase original cluster $development 720
RunCase original safelong $development 720 721
RunCase loose2 long $development 720
foreach($mode in 'loose2','retain','loose2retain'){RunCase $mode uniform $development}
RunCase loose2demand original $development
foreach($mode in 'original','loose1','loose2','loose3','loose2demand'){RunCase $mode field $heldOut}
foreach($mode in 'original','loose2','loose2demand'){
    RunCase $mode warm $heldOut 120 121 10 0
    RunCase $mode switch $heldOut 240
}
RunCase loose2demand mild $heldOut 120 121 -7.7 7.1
RunCase loose2demand cold $heldOut 120 121 -31.1 7.1
foreach($mode in 'loose2demand','loose2demandpayoff'){
    RunCase $mode pilotfield (201..205)
    RunCase $mode pilotcold (201..205) 120 121 -31.1 7.1
    RunCase $mode pilotmild (201..205) 120 121 -7.7 7.1
}
