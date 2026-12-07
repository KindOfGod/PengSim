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
        ValidParameters with { PenguinKind = PenguinKind.Thermal, ThermalRules = new(5, 30, 7, 2) },
        ValidParameters with { PenguinKind = PenguinKind.Thermal, ThermalRules = new(5, 30, 7, 2), InitialMargin = 2 },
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
    [InlineData("8y3y5yCy0y0y2Ay7y0z6A0Ey0z4C9y0znEC4")]
    [InlineData("8y3y5yCy0y1y2Ay7y0z6A0Ey0z4C9y0znEC4y5z1Ez7z2")]
    public void Legacy_codes_have_zero_margin_and_reencode_byte_for_byte(string code)
    {
        var decoded = _codec.Decode(code);

        Assert.Equal((ushort)0, decoded.InitialMargin);
        Assert.Equal(code, _codec.Encode(decoded));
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

    [Theory]
    [InlineData("0z1Ez5z1")]
    [InlineData("5z1Ez5")]
    [InlineData("5z1Ez0z1")]
    public void Thermal_code_validates_its_movement_settings(string invalidSettings)
    {
        var thermal = ValidParameters with { PenguinKind = PenguinKind.Thermal };
        var code = ReplaceSegment(_codec.Encode(thermal), 11, invalidSettings);
        Assert.ThrowsAny<ArgumentException>(() => _codec.Decode(code));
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
