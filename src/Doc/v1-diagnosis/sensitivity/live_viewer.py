"""Apply the live viewer's changes to a private copy of the ordinary terminal UI."""
import shutil
from pathlib import Path


def apply_live(ui, edit):
    overlay = Path(__file__).with_name('live')
    renderer = ui / 'Rendering'
    shutil.copyfile(overlay / 'WindowsTerminalOutput.cs', renderer / 'WindowsTerminalOutput.cs')
    shutil.copyfile(overlay / 'ThermalCommand.cs', ui / 'Session/ThermalCommand.cs')

    contract = renderer / 'IEnvironmentDrawer.cs'
    edit(contract, 'void Show(', 'bool Show(')
    edit(contract, 'string parameterCode);', 'string parameterCode, ISimulationEngine? live = null);')

    frame = renderer / 'FrameRenderer.cs'
    edit(frame, '$"Iteration {iteration}/{lastIteration}", AccentColor);',
         'lastIteration < 0 ? $"Minute {iteration} | LIVE" : $"Iteration {iteration}/{lastIteration}", AccentColor);')

    drawer = renderer / 'EnvironmentDrawer.cs'
    edit(drawer, 'public void Show(', 'public bool Show(')
    edit(drawer, 'string parameterCode)', 'string parameterCode, ISimulationEngine? live = null)')
    edit(drawer, 'var speed = 0;', 'var speed = live is null ? 0 : 9;')
    edit(drawer, '            var preparing = Timestamp();',
         '''            if (live is not null && OperatingSystem.IsWindows()) Console.Title = $"{simulationName} | Minute {iteration}";
            var preparing = Timestamp();''')
    edit(drawer, 'parameterCode, iteration, frames.Count - 1,',
         'parameterCode, iteration, live is null ? frames.Count - 1 : -1,')
    edit(drawer, 'Draw(layout, null, RedirectedOutputWidth, RedirectedOutputHeight);\n            return;',
         'Draw(layout, null, RedirectedOutputWidth, RedirectedOutputHeight);\n            return false;')
    edit(drawer, '                    iteration = Math.Clamp(iteration +',
         '''                    if (input.Key == ConsoleKey.RightArrow && live is not null && iteration == frames.Count - 1)
                    {
                        if (live.IsExhausted) return true;
                        live.Step();
                    }
                    iteration = Math.Clamp(iteration +''')
    edit(drawer, '                    return;\n', '                    return false;\n')
    edit(drawer, '                var due = 1 + (now - nextFrame).Ticks / interval.Ticks;',
         '''                if (live is not null && iteration == frames.Count - 1)
                {
                    if (live.IsExhausted) return true;
                    live.Step();
                }
                var due = live is null ? 1 + (now - nextFrame).Ticks / interval.Ticks : 1;''')
    edit(drawer, 'nextFrame += interval * advance;',
         'nextFrame = live is null ? nextFrame + interval * advance : now + interval;')
    edit(drawer, 'if (iteration == frames.Count - 1)\n', 'if (live is null && iteration == frames.Count - 1)\n')
