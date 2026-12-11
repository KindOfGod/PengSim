using System.Buffers.Binary;
using System.Security.Cryptography;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

namespace PengSim.BL.Tests;

public sealed class ThermalModelTests
{
    private const string DemoCode = "5y5y5y2y0y0y1y7y0z6978y0z76Cy0zn91A";
    private const string ThermalCode = "5y5y5y2y0y1y1y7y0z6978y0z76Cy0zn91A";
    private static readonly ISimulationParametersCodec Codec = new SimulationParametersCodec(new EnvironmentFunctionFactory());
    private static readonly PenguinPosition Here = new(8, 8);
    private static readonly SimulationParameters Storm = new()
    {
        SideA = 9, SideB = 9, SideC = 9, PenguinPopulation = 4,
        PenguinDistribution = PenguinDistribution.Uniform, PenguinKind = PenguinKind.Thermal,
        Seed = 1, SimulatedSteps = 7, WindDirection = new ConstantFunction(27000),
        WindSpeed = new ConstantFunction(1900), Temperature = new ConstantFunction(-2330)
    };

    [Fact]
    public void Demo_code_stays_canonical_and_thermal_without_a_suffix_uses_the_default_rules()
    {
        var demo = Codec.Decode(DemoCode);
        Assert.Equal(PenguinKind.CenterApproaching, demo.PenguinKind);
        Assert.Equal(DemoCode, Codec.Encode(demo));
        Assert.Equal(ThermalRuleSettings.Default, Codec.Decode(ThermalCode).ThermalSettings);
    }

    [Theory]
    [InlineData("ZSE", ThermalWindLaw.Direct, ThermalHeatLaw.Linear, "ZSEy0y0")]
    [InlineData("ESZ", ThermalWindLaw.Quadratic, ThermalHeatLaw.Quadratic, "ESZy2y1")]
    [InlineData("SEZ", ThermalWindLaw.Linear, ThermalHeatLaw.Linear, "SEZy1y0")]
    public void Parameter_code_replays_all_three_choices(
        string order, ThermalWindLaw wind, ThermalHeatLaw heat, string suffix)
    {
        var code = ThermalCode + "y" + suffix;
        var decoded = Codec.Decode(code);
        Assert.Equal(new ThermalRuleSettings(order, wind, heat), decoded.ThermalSettings);
        Assert.Equal(code, Codec.Encode(decoded));
    }

    [Theory]
    [InlineData("ZSSy0y0")]
    [InlineData("ZSEy3y0")]
    [InlineData("ZSEy0y2")]
    public void Invalid_priority_or_physics_is_rejected_when_reading_a_code(string suffix)
    {
        Assert.ThrowsAny<ArgumentException>(() => Codec.Decode(ThermalCode + "y" + suffix));
    }

    [Theory]
    [InlineData(ThermalWindLaw.Direct, ThermalHeatLaw.Linear, 19.0, -18.484)]
    [InlineData(ThermalWindLaw.Linear, ThermalHeatLaw.Quadratic, 8.3125, -20.892)]
    [InlineData(ThermalWindLaw.Quadratic, ThermalHeatLaw.Quadratic, 10.984375, -20.892)]
    public void Equally_dense_sites_have_different_wind_and_air_temperatures_under_the_selected_laws(
        ThermalWindLaw wind, ThermalHeatLaw heat, double windSpeed, double air)
    {
        var settings = new ThermalRuleSettings("ZSE", wind, heat);
        using var engine = Place(Storm with { ThermalSettings = settings },
            Here, new(9, 8), new(9, 9), new(8, 9), new(6, 8), new(5, 8));
        Assert.Equal(3d, State(engine, "neighbors"));
        Assert.Equal(windSpeed, State(engine, "cell_wind_m_s"), 10);
        Assert.Equal(air, State(engine, "cell_air_c"), 10);
    }

    [Fact]
    public void A_blocked_local_improvement_cannot_fall_back_to_a_worse_free_field()
    {
        // Northeast is the only better site; it starts occupied and three worse cells are free.
        // If the occupant leaves before resolution the northeast step is also valid.
        var best = new PenguinPosition(9, 9);
        var blocked = false;
        foreach (ushort seed in new ushort[] {1, 2, 3, 4})
        {
            using var engine = Place(Storm with { Seed = seed }, Here, new(9, 8), best, new(8, 9));
            engine.Step();
            var actual = engine.Iterations[1].Positions[0];
            Assert.Contains(actual, new[] { Here, best });
            blocked |= actual == Here;
        }
        Assert.True(blocked);
    }

    [Fact]
    public void Sight_still_draws_an_isolated_bird_toward_a_visible_group_after_an_unhelpful_local_choice()
    {
        var parameters = Storm with { ThermalSettings = new("ESZ", ThermalWindLaw.Direct, ThermalHeatLaw.Linear),
            Temperature = new ConstantFunction(-1860), WindSpeed = new ConstantFunction(710) };
        using var engine = Place(parameters, Here, new(11, 8));
        engine.Step();
        Assert.Equal(new PenguinPosition(9, 8), engine.Iterations[1].Positions[0]);
        Assert.Equal(3d, State(engine, "rule"));
    }

    [Fact]
    public void Exploration_requires_five_unchanged_unfavorable_stationary_minutes()
    {
        var parameters = Storm with { Temperature = new ConstantFunction(-1860), WindSpeed = new ConstantFunction(710) };
        using var engine = Place(parameters, Here);
        for (var minute = 1; minute <= 7; minute++)
        {
            var before = engine.Iterations[^1].Positions[0];
            engine.Step();
            Assert.Equal(minute == 6, engine.Iterations[^1].Positions[0] != before);
            Assert.Equal(minute == 6 ? 4d : 1d, State(engine, "rule"));
        }
    }

    [Fact]
    public void Seed_901_reproduces_the_recorded_strict_CSharp_control_trajectory()
    {
        // Reference: FF1 C# control CSV, ZSE/direct/linear, initial birds in a centered hex of side 35.
        // The surrounding map has 1002 extra rings; both the tested engine and its sampler share one RNG.
        var parameters = Storm with { SideA = 1037, SideB = 1037, SideC = 1037, Seed = 901,
            PenguinPopulation = 500, SimulatedSteps = 1000 };
        IHexMap inner = new HexMap(35, 35, 35);
        using var engine = Create(new Placement(random =>
        {
            var p = inner.GetRandomPosition(random);
            return new PenguinPosition((ushort)(1002 + p.Q), (ushort)(1002 + p.R));
        }));
        engine.CreateSimulation(Codec.Encode(parameters), LoggingKind.None, 1).Exec();

        using var trajectory = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var bytes = new byte[4 * parameters.PenguinPopulation];
        foreach (var frame in engine.Iterations)
        {
            for (var i = 0; i < frame.Positions.Count; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4 * i), frame.Positions[i].Q);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4 * i + 2), frame.Positions[i].R);
            }
            trajectory.AppendData(bytes);
        }
        Assert.Equal("20BDB9B016D2CBB75127929B025D7A0EE193B000D066D9A1C444C65DB677B40E",
            Convert.ToHexString(trajectory.GetHashAndReset()));
    }

    private static SimulationEngine Place(SimulationParameters parameters, params PenguinPosition[] initial)
    {
        var positions = new Queue<PenguinPosition>(initial);
        var engine = Create(new Placement(_ => positions.Dequeue()));
        engine.CreateSimulation(parameters with { PenguinPopulation = (ushort)initial.Length }, LoggingKind.None, 1);
        return engine;
    }

    private static SimulationEngine Create(IPenguinDistributionFactory placement)
    {
        return new SimulationEngine(Codec, new PenguinFactory(), placement, new LoggerFactory());
    }

    private static double State(ISimulationEngine engine, string column)
    {
        var penguin = Assert.IsType<ThermalPenguin>(engine.Penguins[1]);
        var values = new double[penguin.StateColumns.Count];
        penguin.WriteState(values);
        return values[Array.IndexOf(penguin.StateColumns.ToArray(), column)];
    }

    private sealed class Placement(Func<Random, PenguinPosition> sample) : IPenguinDistributionFactory
    {
        public IPenguinDistribution Create(PenguinDistribution kind, IHexMap map, Random random)
        {
            return new Sampler(() => sample(random));
        }
    }

    private sealed class Sampler(Func<PenguinPosition> sample) : IPenguinDistribution
    {
        public PenguinPosition Sample()
        {
            return sample();
        }
    }
}
