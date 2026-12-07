using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Logger;
using PengSim.UI.Map;
using PengSim.UI.Rendering;

namespace PengSim.UI.Session;

/// <summary>Runs a repeatable colony from the command line and reuses the terminal viewer for playback.</summary>
internal static class ThermalCommand
{
    public static void Run(ThermalRunOptions options, ISimulationEngine engine, ISimulationParametersCodec codec,
        IEnvironmentDrawer drawer)
    {
        engine.CreateSimulation(options.Parameters, options.Logging, options.LogInterval);
        engine.Exec();
        var frames = engine.Iterations;
        var code = codec.Encode(options.Parameters);
        if (!options.Headless)
        {
            var weather = engine.Weather ?? throw new InvalidOperationException("Run has no weather.");
            drawer.Show(frames, weather, new HexFootprint(frames[0].Map),
                $"Thermal colony | {engine.Penguins.Count} penguins", code);
        }

        var first = frames[0].Positions[0];
        var last = frames[^1].Positions[0];
        Console.WriteLine($"Steps: {frames.Count - 1}/{options.Parameters.SimulatedSteps} | Penguins: {engine.Penguins.Count} | Seed: {options.Parameters.Seed}");
        Console.WriteLine($"Map side: {options.Parameters.SideA} | Initial empty rings: {options.Parameters.InitialMargin}");
        Console.WriteLine($"Moves: {CountMoves(frames)} | Penguins with at least 3 neighbours: {CountDense(frames[0])} -> {CountDense(frames[^1])}");
        Console.WriteLine($"Penguin 1 (q,r): ({first.Q},{first.R}) -> ({last.Q},{last.R})");
        Console.WriteLine($"Reserve exhausted: {engine.IsExhausted}");
        Console.WriteLine($"Simulation code: {code}");
        if (options.Logging == LoggingKind.Csv)
        {
            Console.WriteLine($"CSV directory: {Path.GetFullPath(Path.Combine("logs", "csv"))}");
        }
    }

    private static long CountMoves(IReadOnlyList<ISimulationStep> frames)
    {
        var moves = 0L;
        for (var step = 1; step < frames.Count; step++)
        {
            var before = frames[step - 1].Positions;
            var after = frames[step].Positions;
            for (var index = 0; index < after.Count; index++)
            {
                if (before[index] != after[index])
                {
                    moves++;
                }
            }
        }

        return moves;
    }

    private static int CountDense(ISimulationStep frame)
    {
        var occupied = frame.Positions.ToHashSet();
        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        var dense = 0;
        foreach (var position in frame.Positions)
        {
            var count = frame.Map.GetNeighbors(position, neighbors);
            var adjacent = 0;
            foreach (var neighbor in neighbors[..count])
            {
                if (occupied.Contains(neighbor))
                {
                    adjacent++;
                }
            }

            if (adjacent >= 3)
            {
                dense++;
            }
        }

        return dense;
    }
}
