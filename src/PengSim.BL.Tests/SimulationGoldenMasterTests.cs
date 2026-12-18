using System.Security.Cryptography;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

namespace PengSim.BL.Tests;

/// <summary>Pins whole runs by hashing all positions and penguin states across every frame.</summary>
public sealed class SimulationGoldenMasterTests
{
    /// <summary>The scenarios; together they reach every planning stage.</summary>
    private static readonly Dictionary<string, SimulationParameters> Scenarios = new()
    {
        ["center_uniform"] = Parameters(PenguinKind.CenterApproaching, 6, 7, 5, 40, PenguinDistribution.Uniform, 30),
        ["center_cluster"] = Parameters(PenguinKind.CenterApproaching, 9, 5, 8, 60, PenguinDistribution.Cluster, 20),
        ["huddle_calm"] = Parameters(PenguinKind.Huddle, 12, 12, 12, 60, PenguinDistribution.Uniform, 60) with
        {
            WindSpeed = new ConstantFunction(0),
        },
        ["huddle_turning_wind"] = Parameters(PenguinKind.Huddle, 15, 15, 15, 120, PenguinDistribution.CenteredUniform, 80) with
        {
            WindDirection = new SineFunction(9000, 6000, 40, 0),
            WindSpeed = new SineFunction(100, 80, 30, 5),
            Temperature = new LinearFunction(50, 150, 80),
        },
        ["huddle_cluster_storm"] = Parameters(PenguinKind.Huddle, 20, 20, 20, 250, PenguinDistribution.Cluster, 80) with
        {
            WindDirection = new ConstantFunction(4500),
            WindSpeed = new ConstantFunction(200),
            Hyperparameters = new HuddleHyperparameters(2, 3, 3, 2),
        },
        ["huddle_short_sight"] = Parameters(PenguinKind.Huddle, 10, 14, 9, 70, PenguinDistribution.Uniform, 60) with
        {
            WindDirection = new StepFunction(27000, 18000, 30),
            Hyperparameters = new HuddleHyperparameters(1, 2, 1, 1),
        },
        ["huddle_wind_only"] = Parameters(PenguinKind.Huddle, 12, 12, 12, 80, PenguinDistribution.CenteredUniform, 60) with
        {
            WindDirection = new ConstantFunction(31000),
            Hyperparameters = new HuddleHyperparameters(0, 2, 6, 8),
        },
        ["huddle_no_weights"] = Parameters(PenguinKind.Huddle, 8, 8, 8, 30, PenguinDistribution.Uniform, 30) with
        {
            Hyperparameters = new HuddleHyperparameters(0, 0, 4, 3),
        },
        ["huddle_default_dense"] = Parameters(PenguinKind.Huddle, 25, 25, 25, 600, PenguinDistribution.Uniform, 50) with
        {
            WindDirection = new ConstantFunction(20000),
            Temperature = new ConstantFunction(150),
        },
    };

    /// <summary>Reference hashes including the normalized huddle scores.</summary>
    private static readonly Dictionary<string, string> ExpectedHashes = new()
    {
        ["center_uniform"] = "2C33369638840C03679CBABA933F4EE2D3C1BAE1FE1E9D801DFC5EC93595CE4A",
        ["center_cluster"] = "CA411EA3953FA86FDB94BCDBE7985DD113BDAEE70F04916DD7D591298E80790F",
        ["huddle_calm"] = "42127CF51076CD8B1B07893E417653D4B4FA16D5EDCF5020CE859069FA97025F",
        ["huddle_turning_wind"] = "AE681F9564467C1E4031D105807E722311DB93689404E93731C8375225DA3B41",
        ["huddle_cluster_storm"] = "304C0FC43894B8B85EFF0974BC775A647FF9A3FF54D1ADDA2664318589A1260B",
        ["huddle_short_sight"] = "733D42E8A9BCACA80279E3BCAC4B1B0B22C34D9066D5315A02C42EF0716E95C1",
        ["huddle_wind_only"] = "DDE8E97869FD4381864D319B5D49E7CA42BF90DC8E628F372EA5FB0B1529D49D",
        ["huddle_no_weights"] = "FEECF691EC77B63914E3B90D7DEFB1D4F7BF279A803F282F6C9716C92FE5F0D5",
        ["huddle_default_dense"] = "A007DCBBE36933E817C602160B47F95BF6FBE8E164AD81228C6E4D6A0E3A8543",
    };

    public static TheoryData<string> ScenarioNames => new(Scenarios.Keys);

    [Theory]
    [MemberData(nameof(ScenarioNames))]
    public void Run_matches_the_recorded_hash(string scenario)
    {
        Assert.Equal(ExpectedHashes[scenario], RunAndHash(Scenarios[scenario]));
    }

    [Fact]
    public void Proportional_integer_weights_produce_identical_positions_and_states()
    {
        var parameters = Scenarios["huddle_turning_wind"];
        var scaled = parameters with
        {
            Hyperparameters = parameters.Hyperparameters with { NeighborWeight = 4, WindWeight = 2 },
        };
        Assert.Equal(RunAndHash(parameters), RunAndHash(scaled));
    }

    private static SimulationParameters Parameters(PenguinKind kind, ushort sideA, ushort sideB, ushort sideC,
        ushort population, PenguinDistribution distribution, int steps)
    {
        return new SimulationParameters
        {
            SideA = sideA,
            SideB = sideB,
            SideC = sideC,
            PenguinPopulation = population,
            PenguinDistribution = distribution,
            PenguinKind = kind,
            Seed = 1234,
            SimulatedSteps = steps,
            WindDirection = new ConstantFunction(9000),
        };
    }

    /// <summary>Runs the scenario and hashes every frame.</summary>
    private static string RunAndHash(SimulationParameters parameters)
    {
        using var engine = new SimulationEngine(
            new SimulationParametersCodec(new EnvironmentFunctionFactory()),
            new PenguinFactory(), new PenguinDistributionFactory(), new LoggerFactory());
        engine.CreateSimulation(parameters, LoggingKind.None, 1);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendFrame(hash, engine);
        for (var step = 0; step < parameters.SimulatedSteps; step++)
        {
            engine.Step();
            AppendFrame(hash, engine);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void AppendFrame(IncrementalHash hash, ISimulationEngine engine)
    {
        foreach (var position in engine.Iterations[^1].Positions)
        {
            hash.AppendData(BitConverter.GetBytes(position.Q));
            hash.AppendData(BitConverter.GetBytes(position.R));
        }

        for (ushort id = 1; id <= engine.Penguins.Count; id++)
        {
            var penguin = engine.Penguins[id];
            var state = new double[penguin.StateColumns.Count];
            penguin.WriteState(state);
            foreach (var value in state)
            {
                hash.AppendData(BitConverter.GetBytes(value));
            }
        }
    }
}
