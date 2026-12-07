using PengSim.BL.Contracts;
using PengSim.BL.Model.Logger;
using PengSim.UI.Map;
using PengSim.UI.Rendering;

namespace PengSim.UI.Session;

internal static class ThermalCommand
{
    public static void Run(ThermalRunOptions options, ISimulationEngine engine, ISimulationParametersCodec codec,
        IEnvironmentDrawer drawer)
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
            throw new InvalidOperationException("The live viewer requires an interactive terminal.");
        WindowsTerminalOutput.Enable();
        var parameters = options.Parameters;
        for (long run = 1; ; run++)
        {
            engine.CreateSimulation(parameters, LoggingKind.None, 1);
            var frames = engine.Iterations;
            var repeat = drawer.Show(frames, engine.Weather!, new HexFootprint(frames[0].Map),
                $"PengSim Live | Run {run} | Seed {parameters.Seed} | {engine.Penguins.Count} penguins",
                codec.Encode(parameters), engine);
            if (!repeat) return;
        }
    }
}
