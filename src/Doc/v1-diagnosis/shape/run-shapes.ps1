param([Parameter(Mandatory)][string]$BaselineDll,
      [Parameter(Mandatory)][string]$CandidateDll,
      [Parameter(Mandatory)][string]$OutputDirectory,
      [string]$Dotnet='dotnet',
      [ValidateSet('both','baseline','candidate')][string]$Policy='both',
      [ValidateSet('all','150','210','270','330','calm')][string]$Condition='all')
$ErrorActionPreference='Stop'
$paths=@{baseline=(Resolve-Path $BaselineDll).Path;candidate=(Resolve-Path $CandidateDll).Path}
$root=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$policies=if($Policy -eq 'both'){@('baseline','candidate')}else{@($Policy)}
$conditions=if($Condition -eq 'all'){@('150','210','270','330','calm')}else{@($Condition)}
foreach($p in $policies){foreach($c in $conditions){foreach($seed in 101..105){
    $folder=Join-Path $root "$p/$c/$seed"
    if(Test-Path -LiteralPath $folder){throw "Run already exists: $folder"}
    [IO.Directory]::CreateDirectory($folder) | Out-Null
    $speed=if($c -eq 'calm'){'0'}else{'7.1'}
    $bearing=if($c -eq 'calm'){'150'}else{$c}
    Push-Location $folder
    try {
        $result=& $Dotnet $paths[$p] --thermal --ancel-2008 --seed $seed --csv --log-interval 60 --headless --direction $bearing --wind $speed
        if($LASTEXITCODE -ne 0 -or !($result -match 'Steps: 120/120')){throw "Failed run $folder"}
        [IO.File]::WriteAllLines((Join-Path $folder 'summary.txt'),[string[]]$result)
    } finally { Pop-Location }
}}}
