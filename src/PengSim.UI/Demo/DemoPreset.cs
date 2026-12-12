using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.UI.Demo;

/// <summary>The built-in demo run, used by the demo menu entry and when input or output is redirected.</summary>
internal static class DemoPreset
{
    private const ushort HexSideLength = 100;
    private const ushort PenguinCount = 500;
    private const ushort IterationCount = 1_000;
    private const int TemperatureHundredths = -2000;

    /// <summary>The display name of the demo run.</summary>
    public const string Name = "Penguin demo";

    /// <summary>Gets the demo parameters. The placement seed is chosen once per process.</summary>
    public static ISimulationParameters Parameters { get; } = new SimulationParameters
    {
        SideA = HexSideLength,
        SideB = HexSideLength,
        SideC = HexSideLength,
        PenguinPopulation = PenguinCount,
        PenguinDistribution = PenguinDistribution.CenteredUniform,
        PenguinKind = PenguinKind.DenseEdgeHuddle,
        Hyperparameters = HuddleHyperparameters.LeewardDefault,
        Seed = (ushort)Random.Shared.Next(ushort.MaxValue + 1),
        SimulatedSteps = IterationCount,
        WindDirection = new ConstantFunction(18000),
        WindSpeed = new ConstantFunction(500),
        Temperature = new ConstantFunction(TemperatureHundredths),
    };
}
