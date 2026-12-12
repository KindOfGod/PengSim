using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

namespace PengSim.BL.Tests;

public sealed class SimulationParametersCodecTests
{
    private const char Delimiter = 'y';
    private const int PenguinKindSegment = 5;
    private const int WindDirectionSegment = 8;
    private const int TemperatureSegment = 10;

    private static readonly SimulationParameters ValidParameters = new()
    {
        SideA = 8,
        SideB = 3,
        SideC = 5,
        PenguinPopulation = 12,
        PenguinDistribution = PenguinDistribution.Uniform,
        PenguinKind = PenguinKind.CenterApproaching,
        Seed = 42,
        SimulatedSteps = 7,
        WindDirection = new ConstantFunction(27150),
        WindSpeed = new ConstantFunction(1225),
        Temperature = new ConstantFunction(-3780),
    };

    private readonly ISimulationParametersCodec _codec = new SimulationParametersCodec(new EnvironmentFunctionFactory());

    public static TheoryData<SimulationParameters> Parameters =>
    [
        ValidParameters,
        ValidParameters with { PenguinKind = PenguinKind.Huddle, Hyperparameters = new HuddleHyperparameters(0, 17, 8, 7) },
        new SimulationParameters
        {
            SideA = 125,
            SideB = 125,
            SideC = 125,
            PenguinPopulation = 500,
            PenguinDistribution = PenguinDistribution.Uniform,
            PenguinKind = PenguinKind.CenterApproaching,
            Seed = 0,
            SimulatedSteps = 1_000,
            WindDirection = new ConstantFunction(0),
            WindSpeed = new ConstantFunction(0),
            Temperature = new ConstantFunction(-2000),
        },
        ValidParameters with
        {
            SideA = 1,
            SideB = 1,
            SideC = ushort.MaxValue,
            PenguinPopulation = 1,
            Seed = ushort.MaxValue,
            SimulatedSteps = ushort.MaxValue,
        },
        ValidParameters with
        {
            WindDirection = new LinearFunction(-9000, 36000, 5),
            WindSpeed = new StepFunction(500, 2500, 3),
            Temperature = new SineFunction(-500, 300, 24, 0),
        },
        ValidParameters with
        {
            WindSpeed = new SineFunction(1000, -1000, 4, 2),
            Temperature = new StepFunction(0, -9000, 0),
        },
        ValidParameters with { WindDirection = new ConstantFunction(int.MinValue) },
        ValidParameters with { WindDirection = new ConstantFunction(int.MaxValue) },
    ];

    public static TheoryData<IEnvironmentFunction, string> EncodedTemperatures => new()
    {
        { new ConstantFunction(0), "0" },
        { new ConstantFunction(500), "0z1F4" },
        { new ConstantFunction(-500), "0zn1F4" },
        { new LinearFunction(-1000, 300, 500), "1zn3E8z12Cz1F4" },
        { new SineFunction(-500, 300, 24, 0), "2zn1F4z12Cz18" },
        { new SineFunction(0, 300, 24, 6), "2z0z12Cz18z6" },
        { new StepFunction(500, 2500, 0), "3z1F4z9C4" },
    };

    [Theory]
    [MemberData(nameof(Parameters))]
    public void Decode_of_Encode_returns_the_input(SimulationParameters parameters)
    {
        var decoded = _codec.Decode(_codec.Encode(parameters));

        Assert.Equal<ISimulationParameters>(parameters, decoded);
    }

    [Theory]
    [MemberData(nameof(Parameters))]
    public void Encode_of_Decode_returns_the_input(SimulationParameters parameters)
    {
        var code = _codec.Encode(parameters);

        Assert.Equal(code, _codec.Encode(_codec.Decode(code)));
    }

    [Theory]
    [MemberData(nameof(Parameters))]
    public void Code_is_one_word_that_a_double_click_selects(SimulationParameters parameters)
    {
        var code = _codec.Encode(parameters);

        Assert.All(code, character => Assert.True(char.IsAsciiLetterOrDigit(character), $"'{character}' splits the code."));
    }

    [Theory]
    [MemberData(nameof(EncodedTemperatures))]
    public void Environment_segment_holds_the_kind_and_coefficients_without_trailing_zeros(
        IEnvironmentFunction temperature, string expectedSegment)
    {
        var code = _codec.Encode(ValidParameters with { Temperature = temperature });

        Assert.Equal(expectedSegment, code.Split(Delimiter)[TemperatureSegment]);
    }

    [Fact]
    public void Decode_fills_omitted_trailing_coefficients_with_zero()
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), TemperatureSegment, "2zn1F4z12Cz18");

        var temperature = _codec.Decode(code).Temperature;

        Assert.Equal(EnvironmentFunctionKind.Sine, temperature.Kind);
        Assert.Equal([-500, 300, 24, 0], temperature.Coefficients);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Decode_rejects_a_wrong_segment_count(int extraSegments)
    {
        var segments = _codec.Encode(ValidParameters).Split(Delimiter).ToList();
        if (extraSegments < 0)
        {
            segments.RemoveAt(segments.Count - 1);
        }
        else
        {
            segments.Add("0");
        }

        var code = string.Join(Delimiter, segments);

        Assert.Throws<ArgumentException>(() => _codec.Decode(code));
    }

    [Fact]
    public void Decode_rejects_an_empty_code()
    {
        Assert.Throws<ArgumentException>(() => _codec.Decode(""));
    }

    [Fact]
    public void Decode_rejects_a_segment_that_is_not_hex()
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), 0, "zz");

        Assert.Throws<FormatException>(() => _codec.Decode(code));
    }

    [Fact]
    public void Decode_rejects_a_whole_number_that_does_not_fit_a_ushort()
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), 0, "10000");

        Assert.Throws<OverflowException>(() => _codec.Decode(code));
    }

    [Fact]
    public void Decode_rejects_a_side_without_cells()
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), 0, "0");

        Assert.ThrowsAny<ArgumentException>(() => _codec.Decode(code));
    }

    [Fact]
    public void Decode_rejects_an_unknown_distribution()
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), 4, "FF");

        Assert.ThrowsAny<ArgumentException>(() => _codec.Decode(code));
    }

    [Fact]
    public void Decode_rejects_an_unknown_penguin_kind()
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), PenguinKindSegment, "FF");

        Assert.ThrowsAny<ArgumentException>(() => _codec.Decode(code));
    }

    [Theory]
    [InlineData(PenguinKind.CenterApproaching, false, "0")]
    [InlineData(PenguinKind.Huddle, false, "1z2z1zFz4")]
    [InlineData(PenguinKind.Huddle, true, "1zCz3z29z4")]
    public void Encode_writes_the_kind_and_all_of_its_hyperparameters_into_one_segment(PenguinKind kind, bool custom,
        string expected)
    {
        var hyperparameters = custom ? new HuddleHyperparameters(12, 3, 41, 4) : kind.DefaultHyperparameters();
        var code = _codec.Encode(ValidParameters with { PenguinKind = kind, Hyperparameters = hyperparameters });

        Assert.Equal(expected, code.Split(Delimiter)[PenguinKindSegment]);
        Assert.Equal(11, code.Split(Delimiter).Length);
    }

    [Theory]
    [InlineData("1", 2, 1, 15, 4)]
    [InlineData("1z5", 5, 1, 15, 4)]
    [InlineData("1z5z0zC", 5, 0, 12, 4)]
    [InlineData("1z0z2", 0, 2, 15, 4)]
    [InlineData("1z1z1z1z2", 1, 1, 1, 2)]
    public void Decode_takes_the_kind_defaults_for_missing_trailing_hyperparameters(
        string segment, int neighbor, int wind, int sight, int forecast)
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), PenguinKindSegment, segment);

        var expected = new HuddleHyperparameters((ushort)neighbor, (ushort)wind, (ushort)sight, (ushort)forecast);
        Assert.Equal(expected, _codec.Decode(code).Hyperparameters);
    }

    [Theory]
    [InlineData("0z1")]
    [InlineData("1z1z1z1z1z1")]
    [InlineData("1z1z1z0")]
    [InlineData("1z1z1z1z0")]
    [InlineData("2")]
    [InlineData("B")]
    public void Decode_rejects_hyperparameters_the_kind_does_not_take_or_accept(string segment)
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), PenguinKindSegment, segment);

        Assert.ThrowsAny<ArgumentException>(() => _codec.Decode(code));
    }

    [Theory]
    [InlineData("1z")]
    [InlineData("1zG")]
    public void Decode_rejects_a_hyperparameter_that_is_not_hex(string segment)
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), PenguinKindSegment, segment);

        Assert.Throws<FormatException>(() => _codec.Decode(code));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0z")]
    [InlineData("0zn")]
    [InlineData("0z-1F4")]
    [InlineData("0zN1F4")]
    [InlineData("0zG")]
    [InlineData("0z+1")]
    public void Decode_rejects_an_environment_segment_that_is_not_hex(string segment)
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), WindDirectionSegment, segment);

        Assert.Throws<FormatException>(() => _codec.Decode(code));
    }

    [Theory]
    [InlineData("100z1")]
    [InlineData("0z80000000")]
    [InlineData("0zFFFFFE0C")]
    [InlineData("0zn80000001")]
    public void Decode_rejects_an_environment_number_that_does_not_fit(string segment)
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), WindDirectionSegment, segment);

        Assert.Throws<OverflowException>(() => _codec.Decode(code));
    }

    [Theory]
    [InlineData("4z1")]
    [InlineData("0z1z2")]
    [InlineData("2z0z12Cz1")]
    [InlineData("2z0z12Cz18z18")]
    [InlineData("1z0z1z0")]
    [InlineData("3z0z1zn1")]
    public void Decode_rejects_an_invalid_environment_function(string segment)
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), WindDirectionSegment, segment);

        Assert.ThrowsAny<ArgumentException>(() => _codec.Decode(code));
    }

    [Fact]
    public void Decode_rejects_a_temperature_outside_its_range()
    {
        var code = ReplaceSegment(_codec.Encode(ValidParameters), TemperatureSegment, "0z1771");

        Assert.ThrowsAny<ArgumentException>(() => _codec.Decode(code));
    }

    private static string ReplaceSegment(string code, int index, string segment)
    {
        var segments = code.Split(Delimiter);
        segments[index] = segment;
        return string.Join(Delimiter, segments);
    }
}
