using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

namespace PengSim.BL.Tests;

public sealed class ThermalRunTests
{
    private static readonly SimulationParameters Parameters = new()
    {
        SideA = 8, SideB = 8, SideC = 8,
        PenguinPopulation = 20, Seed = 42, SimulatedSteps = 20,
        PenguinDistribution = PenguinDistribution.Uniform, PenguinKind = PenguinKind.Thermal,
        WindDirection = new ConstantFunction(27000), WindSpeed = new ConstantFunction(500),
        Temperature = new ConstantFunction(-2500), ThermalRules = new(Horizon: 5)
    };

    [Fact]
    public void Replayed_parameter_code_reproduces_legal_positions_and_body_states()
    {
        var codec = new SimulationParametersCodec(new EnvironmentFunctionFactory());
        using var first = new SimulationEngine(codec, new PenguinFactory(), new PenguinDistributionFactory(), new LoggerFactory());
        using var replay = new SimulationEngine(codec, new PenguinFactory(), new PenguinDistributionFactory(), new LoggerFactory());
        first.CreateSimulation(Parameters, LoggingKind.None, 1).Exec();
        replay.CreateSimulation(codec.Encode(Parameters), LoggingKind.None, 1).Exec();
        for (var tick = 1; tick <= Parameters.SimulatedSteps; tick++)
        {
            var frame = first.Iterations[tick];
            Assert.Equal(Parameters.PenguinPopulation, frame.Positions.Distinct().Count());
            Assert.Equal(frame.Positions.ToArray(), replay.Iterations[tick].Positions.ToArray());
            for (var i = 0; i < frame.Positions.Count; i++)
            {
                Assert.InRange(frame.Map.Distance(frame.Positions[i], first.Iterations[tick - 1].Positions[i]), 0, 1);
            }
        }
        foreach (var (id, penguin) in first.Penguins)
        {
            var actual = new double[penguin.StateColumns.Count];
            var replayed = new double[actual.Length];
            Assert.IsType<ThermalPenguin>(penguin).WriteState(actual);
            Assert.IsType<ThermalPenguin>(replay.Penguins[id]).WriteState(replayed);
            Assert.Equal(actual, replayed);
        }
    }

    [Fact]
    public void Exhaustion_completes_the_actual_minute_once_and_stops_the_run()
    {
        var codec = new SimulationParametersCodec(new EnvironmentFunctionFactory());
        using var engine = new SimulationEngine(codec, new LowReserveFactory(), new PenguinDistributionFactory(), new LoggerFactory());
        engine.CreateSimulation(Parameters with { PenguinPopulation = 1 }, LoggingKind.None, 10).Exec();
        Assert.True(engine.IsExhausted);
        Assert.Equal(2, engine.Iterations.Count);
        Assert.Equal(engine.Iterations[0].Positions[0], engine.Iterations[1].Positions[0]);
        engine.Step();
        Assert.Equal(2, engine.Iterations.Count);
    }

    private sealed class LowReserveFactory : IPenguinFactory
    {
        public IPenguin Create(PenguinKind kind, ushort id)
        {
            return new ThermalPenguin(id, new BodyState(25, 36.4, 33));
        }
    }
}
