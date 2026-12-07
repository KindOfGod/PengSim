using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

namespace PengSim.BL.Tests;

public sealed class SimulationEngineTests
{
    private static readonly SimulationParameters ValidParameters = new()
    {
        SideA = 4,
        SideB = 4,
        SideC = 4,
        PenguinPopulation = 5,
        PenguinDistribution = PenguinDistribution.Uniform,
        PenguinKind = PenguinKind.CenterApproaching,
        Seed = 7,
        SimulatedSteps = 25,
        WindDirection = new ConstantFunction(0),
        WindSpeed = new ConstantFunction(0),
        Temperature = new ConstantFunction(0),
    };

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CreateSimulation_rejects_a_log_interval_below_one(int logInterval)
    {
        using var engine = CreateEngine();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => engine.CreateSimulation(ValidParameters, LoggingKind.None, logInterval));
        Assert.Null(engine.Parameters);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(100)]
    public void Log_interval_does_not_change_the_run(int logInterval)
    {
        using var engine = CreateEngine();

        engine.CreateSimulation(ValidParameters, LoggingKind.None, logInterval).Exec();

        Assert.Equal(ValidParameters.SimulatedSteps + 1, engine.Iterations.Count);
    }

    [Theory]
    [InlineData(PenguinDistribution.Uniform)]
    [InlineData(PenguinDistribution.Cluster)]
    public void Padded_map_replays_the_same_initial_positions_by_id(PenguinDistribution distribution)
    {
        const ushort margin = 3;
        var inner = ValidParameters with
        {
            SideA = 7, SideB = 4, SideC = 5, PenguinPopulation = 50,
            PenguinKind = PenguinKind.Thermal, PenguinDistribution = distribution
        };
        var padded = inner with
        {
            SideA = (ushort)(inner.SideA + margin), SideB = (ushort)(inner.SideB + margin),
            SideC = (ushort)(inner.SideC + margin), InitialMargin = margin
        };
        using var engine = CreateEngine();
        engine.CreateSimulation(inner, LoggingKind.None, 1);
        var innerCells = engine.Iterations[0].Positions;
        ISimulationParametersCodec codec = new SimulationParametersCodec(new EnvironmentFunctionFactory());
        engine.CreateSimulation(codec.Encode(padded), LoggingKind.None, 1);
        var paddedCells = engine.Iterations[0].Positions;

        Assert.Equal(innerCells.Count, paddedCells.Count);
        for (var index = 0; index < innerCells.Count; index++)
        {
            var innerCell = innerCells[index];
            var paddedCell = paddedCells[index];
            Assert.Equal(innerCell.Q + margin, (int)paddedCell.Q);
            Assert.Equal(innerCell.R + margin, (int)paddedCell.R);
        }
    }

    private static SimulationEngine CreateEngine()
    {
        return new SimulationEngine(
            new SimulationParametersCodec(new EnvironmentFunctionFactory()),
            new PenguinFactory(),
            new PenguinDistributionFactory(),
            new LoggerFactory());
    }
}
