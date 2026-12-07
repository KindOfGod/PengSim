"""Build the experimental thermal-gated policy in a fresh directory using the ordinary PengSim UI.

python build_preview.py --repo <PengSim> --output <new directory> --dotnet <dotnet.exe> [--live]
The source checkout is read-only. This preview's codes identify initial conditions;
use the same experimental executable to reproduce its behavior.
The live build advances the guarded colony interactively. Run its viewer in a
terminal with --thermal --ancel-2008. Press Q to leave. Use the ordinary build
for headless runs and CSV logging.
"""
import argparse
import shutil
import subprocess
from pathlib import Path


def edit(path, old, new):
    source = path.read_text(encoding='utf-8-sig')
    if source.count(old) != 1:
        raise ValueError(f'Expected exactly one occurrence of {old!r} in {path}')
    path.write_text(source.replace(old, new), encoding='utf-8')


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--repo', required=True, type=Path)
    p.add_argument('--output', required=True, type=Path)
    p.add_argument('--dotnet', default='dotnet')
    p.add_argument('--live', action='store_true', help='build the continuously advancing interactive viewer')
    args = p.parse_args()
    src = args.repo.resolve(strict=True) / 'src'
    dest = args.output.resolve()
    dest.mkdir(parents=True, exist_ok=False)
    for project in ('PengSim.BL', 'PengSim.UI'):
        shutil.copytree(src / project, dest / project, ignore=shutil.ignore_patterns('obj', 'bin'))
    movement = dest / 'PengSim.BL/Model/Penguins/ThermalMovement.cs'
    penguin = dest / 'PengSim.BL/Model/Penguins/ThermalPenguin.cs'
    edit(movement, 'int radius, bool explore, Random random, out int rule)',
         'int radius, bool explore, bool shelterWouldHelp, Random random, out int rule)')
    edit(movement, 'if (LocallyUniform(options))',
         'if (shelterWouldHelp && (LocallyUniform(options) || options[0].Site.NeighborCount <= 2))')
    edit(penguin, 'var index = ThermalMovement.Select',
         '''// Estimate the largest possible local benefit of seeking shelter, including one walking step.
        var sheltered = ThermalBalance.Site(weather, 6, true);
        var f = ThermalBalance.Forecast(_body, sheltered, true, settings.Horizon);
        var bestShelter = new ThermalMovement.Option(current, -1, true, sheltered,
            f.IsAffordable, f.SurvivedHorizon, f.CoreError, f.EnergyJoules);
        var shelterWouldHelp = bestShelter.CompareCost(options[0]) < 0;
        var index = ThermalMovement.Select''')
    edit(penguin, 'settings.SearchRadius, explore, random, out _rule)',
         'settings.SearchRadius, explore, shelterWouldHelp, random, out _rule)')
    if args.live:
        from live_viewer import apply_live
        apply_live(dest / 'PengSim.UI', edit)
    else:
        command = dest / 'PengSim.UI/Session/ThermalCommand.cs'
        edit(command, 'Thermal colony |', 'Experimental shelter search |')
        edit(command, 'Console.WriteLine($"Simulation code: {code}");',
             'Console.WriteLine($"Experimental shelter search, initial-condition code: {code}");')
    subprocess.run([args.dotnet, 'build', str(dest / 'PengSim.UI/PengSim.UI.csproj'),
                    '-c', 'Release', '-p:NuGetAudit=false', '--nologo', '--output', str(dest / 'viewer')],
                   check=True)


if __name__ == '__main__':
    main()
