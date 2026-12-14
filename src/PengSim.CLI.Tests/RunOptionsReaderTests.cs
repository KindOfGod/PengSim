using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;
using PengSim.CLI.Arguments;
using PengSim.CLI.Options;

namespace PengSim.CLI.Tests;

public sealed class RunOptionsReaderTests
{
    /// <summary>Kind 1 on a 30-side map, seed 42, 20 steps, south wind, hyperparameters 2 1 15 4.</summary>
    private const string BaseCode = "1Ey1Ey1Ey64y2y1z2z1zFz4y2Ay14y0z4650y0z1F4y0zn7D0";

    private static readonly string[] Logging = ["--log", "csv", "--log-interval", "5"];

    private static readonly string[] Parameters =
    [
        "--side-a", "30", "--side-b", "30", "--side-c", "30", "--penguins", "100",
        "--distribution", "centereduniform", "--steps", "20", "--seed", "42",
        "--wind-direction", "constant:180", "--wind-speed", "constant:5", "--temperature", "constant:-20",
    ];

    private readonly ISimulationParametersCodec _codec = new SimulationParametersCodec(new EnvironmentFunctionFactory());

    [Fact]
    public void Omitted_wind_speed_and_temperature_use_the_normal_weather()
    {
        var options = Read([.. Logging, .. Parameters[..^4], "--kind", "huddle"]);
        Assert.Equal(BaseCode.Replace("y0z1F4y0zn7D0", "y0z79Ey0zn91A"), _codec.Encode(options.Parameters));
    }

    [Fact]
    public void Options_reproduce_the_code_with_the_kind_defaults()
    {
        var options = Read([.. Logging, .. Parameters, "--kind", "huddle"]);
        Assert.Equal(BaseCode, _codec.Encode(options.Parameters));
        Assert.Equal(LoggingKind.Csv, options.LoggingKind);
        Assert.Equal(5, options.LogInterval);
    }

    [Theory]
    [InlineData("huddle,12,3,41", 12, 3, 41, 4)]
    [InlineData("huddle,12,3,41,2", 12, 3, 41, 2)]
    [InlineData("1,0", 0, 1, 15, 4)]
    [InlineData("Huddle", 2, 1, 15, 4)]
    [InlineData("HUDDLE,5", 5, 1, 15, 4)]
    public void Kind_values_replace_the_defaults_in_order(string kind, int neighbor, int wind, int sight, int forecast)
    {
        var options = Read([.. Logging, .. Parameters, "--kind", kind]);
        Assert.Equal(new HuddleHyperparameters((ushort)neighbor, (ushort)wind, (ushort)sight, (ushort)forecast),
            options.Parameters.Hyperparameters);
    }

    [Fact]
    public void Code_runs_unchanged_without_kind()
    {
        var options = Read([.. Logging, "--code", BaseCode]);
        Assert.Equal(BaseCode, _codec.Encode(options.Parameters));
    }

    [Fact]
    public void Kind_values_replace_only_the_given_hyperparameters_of_a_code()
    {
        // The same run with sight range 10 and forecast steps 2, so code values differ from the kind's defaults.
        const string tunedCode = "1Ey1Ey1Ey64y2y1z2z1zAz2y2Ay14y0z4650y0z1F4y0zn7D0";
        var options = Read([.. Logging, "--code", tunedCode, "--kind", "huddle,7"]);
        var expected = _codec.Decode(tunedCode);
        Assert.Equal(new HuddleHyperparameters(7, 1, 10, 2), options.Parameters.Hyperparameters);
        Assert.Equal(expected.Seed, options.Parameters.Seed);
        Assert.Equal(expected.SimulatedSteps, options.Parameters.SimulatedSteps);
        Assert.Equal(expected.PenguinPopulation, options.Parameters.PenguinPopulation);
        Assert.Equal(options.Parameters.Hyperparameters, _codec.Decode(_codec.Encode(options.Parameters)).Hyperparameters);
    }

    [Theory]
    [InlineData("--code", BaseCode, "--kind", "centerapproaching")]
    [InlineData("--code", BaseCode, "--steps", "5")]
    [InlineData("--code", BaseCode, "--kind", "huddle,1,1,0")]
    [InlineData("--code", BaseCode, "--kind", "huddle,1,2,3,4,5")]
    [InlineData("--code", BaseCode, "--kind", "huddle,x")]
    [InlineData("--code", BaseCode, "--kind", "huddle,")]
    [InlineData("--code", "nonsense", "--kind", "huddle")]
    public void Invalid_code_runs_are_rejected(params string[] arguments)
    {
        Assert.Throws<CommandLineUsageException>(() => Read([.. Logging, .. arguments]));
    }

    [Theory]
    [InlineData("huddle,1,2,3,4,5")]
    [InlineData("centerapproaching,1")]
    [InlineData("nosuchkind")]
    public void Kinds_take_only_their_own_hyperparameters(string kind)
    {
        Assert.Throws<CommandLineUsageException>(() => Read([.. Logging, .. Parameters, "--kind", kind]));
    }

    [Theory]
    [InlineData("--log", "csv")]
    [InlineData("--log", "csv", "--log-interval", "0")]
    [InlineData("--log", "xml", "--log-interval", "1")]
    public void Logging_options_are_required_and_checked(params string[] logging)
    {
        Assert.Throws<CommandLineUsageException>(() => Read([.. logging, "--code", BaseCode]));
    }

    private RunOptions Read(string[] arguments)
    {
        IParameterOptionsReader parameterReader = new ParameterOptionsReader(
            _codec, new EnvironmentFunctionSpec(new EnvironmentFunctionFactory()), new KindOption());
        IRunOptionsReader reader = new RunOptionsReader(parameterReader);
        return reader.Read(new CommandLineArguments(arguments));
    }
}
