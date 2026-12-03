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

    private static SimulationEngine CreateEngine()
    {
        return new SimulationEngine(
            new SimulationParametersCodec(new EnvironmentFunctionFactory()),
            new PenguinFactory(),
            new PenguinDistributionFactory(),
            new LoggerFactory());
    }
}
