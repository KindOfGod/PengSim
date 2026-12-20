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
        ["final_calm"] = Parameters(PenguinKind.Final, 12, 12, 12, 60, PenguinDistribution.Uniform, 60) with
        {
            WindSpeed = new ConstantFunction(0),
        },
        ["final_turning_wind"] = Parameters(PenguinKind.Final, 15, 15, 15, 120, PenguinDistribution.CenteredUniform, 80) with
        {
            WindDirection = new SineFunction(9000, 6000, 40, 0),
            WindSpeed = new SineFunction(100, 80, 30, 5),
            Temperature = new LinearFunction(50, 150, 80),
        },
        ["final_cluster_storm"] = Parameters(PenguinKind.Final, 20, 20, 20, 250, PenguinDistribution.Cluster, 80) with
        {
            WindDirection = new ConstantFunction(4500),
            WindSpeed = new ConstantFunction(200),
            Hyperparameters = new HuddleHyperparameters(2, 3, 3, 2),
        },
        ["final_short_sight"] = Parameters(PenguinKind.Final, 10, 14, 9, 70, PenguinDistribution.Uniform, 60) with
        {
            WindDirection = new StepFunction(27000, 18000, 30),
            Hyperparameters = new HuddleHyperparameters(1, 2, 1, 1),
        },
        ["final_wind_only"] = Parameters(PenguinKind.Final, 12, 12, 12, 80, PenguinDistribution.CenteredUniform, 60) with
        {
            WindDirection = new ConstantFunction(31000),
            Hyperparameters = new HuddleHyperparameters(0, 2, 6, 8),
        },
        ["final_no_weights"] = Parameters(PenguinKind.Final, 8, 8, 8, 30, PenguinDistribution.Uniform, 30) with
        {
            Hyperparameters = new HuddleHyperparameters(0, 0, 4, 3),
        },
        ["final_default_dense"] = Parameters(PenguinKind.Final, 25, 25, 25, 600, PenguinDistribution.Uniform, 50) with
        {
            WindDirection = new ConstantFunction(20000),
            Temperature = new ConstantFunction(150),
        },
    };

    /// <summary>Reference hashes of positions and penguin states, recorded with the final penguin.</summary>
    private static readonly Dictionary<string, string> ExpectedHashes = new()
    {
        ["center_uniform"] = "2C33369638840C03679CBABA933F4EE2D3C1BAE1FE1E9D801DFC5EC93595CE4A",
        ["center_cluster"] = "CA411EA3953FA86FDB94BCDBE7985DD113BDAEE70F04916DD7D591298E80790F",
        ["final_calm"] = "5E6D8ED39E7035682EFB82465260F378A80C091096295D9BFEB6E6248EAD475E",
        ["final_turning_wind"] = "FF5638DFCD4B18650DF1540AEDEA7699ED3B481459680EE6D035B88FB6EEDF8F",
        ["final_cluster_storm"] = "76259C582329E8F545834A5627ED0EF42FF94F68673B445E252ADE62C7DF8F40",
        ["final_short_sight"] = "F4FFF37645EAAE2770EBD1554278886159738ED26857C0C0EC67BC7D16B5EB9D",
        ["final_wind_only"] = "F28A3793FC43C34155B8FDEDA1BBF94FC478B9D79E00695C72F2E9F879597AB0",
        ["final_no_weights"] = "98DB0EB38D900FD5B3CE8D5957B682EDF6784AD0D6984EE0DFCB567506FB5466",
        ["final_default_dense"] = "28F06CEF64B17A084A631658762D9FF3BCF256525440446CACF28D7867EDD9D6",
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
        var parameters = Scenarios["final_turning_wind"];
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
