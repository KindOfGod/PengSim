using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Penguins;
using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <inheritdoc />
/// <param name="codec">Decodes the codes given with <c>--code</c>.</param>
/// <param name="environmentSpec">Reads the wind and temperature functions.</param>
/// <param name="kindOption">Reads the kind and its hyperparameter overrides from <c>--kind</c>.</param>
internal sealed class ParameterOptionsReader(
    ISimulationParametersCodec codec, IEnvironmentFunctionSpec environmentSpec, IKindOption kindOption)
    : IParameterOptionsReader
{
    /// <summary>The wind speed used when <c>--wind-speed</c> is omitted, the normal weather in m/s.</summary>
    private const string NormalWindSpeed = "constant:19.5";

    /// <summary>The temperature used when <c>--temperature</c> is omitted, the normal weather in °C.</summary>
    private const string NormalTemperature = "constant:-23.3";

    /// <inheritdoc />
    public ISimulationParameters Read(ICommandLineArguments arguments)
    {
        var selection = kindOption.Read(arguments) ?? throw new CommandLineUsageException("The option --kind is required.");
        var parameters = new SimulationParameters
        {
            SideA = arguments.GetRequiredNumber<ushort>("side-a"),
            SideB = arguments.GetRequiredNumber<ushort>("side-b"),
            SideC = arguments.GetRequiredNumber<ushort>("side-c"),
            PenguinPopulation = arguments.GetRequiredNumber<ushort>("penguins"),
            PenguinDistribution = arguments.GetRequiredChoice<PenguinDistribution>("distribution"),
            PenguinKind = selection.Kind,
            Hyperparameters = selection.ApplyTo(HuddleHyperparameters.Default),
            Seed = arguments.GetOptionalNumber<ushort>("seed") ?? (ushort)Random.Shared.Next(ushort.MaxValue + 1),
            SimulatedSteps = arguments.GetRequiredNumber<int>("steps"),
            WindDirection = environmentSpec.Parse("wind-direction", arguments.GetRequired("wind-direction")),
            WindSpeed = ReadWeather(arguments, "wind-speed", NormalWindSpeed),
            Temperature = ReadWeather(arguments, "temperature", NormalTemperature),
        };
        return Validated(parameters);
    }

    /// <inheritdoc />
    public ISimulationParameters Decode(string code, ICommandLineArguments arguments)
    {
        var decoded = DecodeCode(code);
        if (kindOption.Read(arguments) is not { } selection)
        {
            return decoded;
        }

        if (selection.Kind != decoded.PenguinKind)
        {
            throw new CommandLineUsageException(
                $"--kind {CommandLineArgumentsExtensions.FormatChoice(selection.Kind)} differs from the code's kind "
                + $"{CommandLineArgumentsExtensions.FormatChoice(decoded.PenguinKind)}.");
        }
        return Validated(WithHyperparameters(decoded, selection.ApplyTo(decoded.Hyperparameters)));
    }

    private ISimulationParameters DecodeCode(string code)
    {
        try
        {
            return codec.Decode(code);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
        {
            throw new CommandLineUsageException($"Invalid parameter code: {exception.Message}");
        }
    }

    private IEnvironmentFunction ReadWeather(ICommandLineArguments arguments, string name, string normal)
    {
        return environmentSpec.Parse(name, arguments.GetOptional(name) ?? normal);
    }

    private static ISimulationParameters WithHyperparameters(ISimulationParameters parameters, HuddleHyperparameters hyperparameters)
    {
        return new SimulationParameters
        {
            SideA = parameters.SideA,
            SideB = parameters.SideB,
            SideC = parameters.SideC,
            PenguinPopulation = parameters.PenguinPopulation,
            PenguinDistribution = parameters.PenguinDistribution,
            PenguinKind = parameters.PenguinKind,
            Hyperparameters = hyperparameters,
            Seed = parameters.Seed,
            SimulatedSteps = parameters.SimulatedSteps,
            WindDirection = parameters.WindDirection,
            WindSpeed = parameters.WindSpeed,
            Temperature = parameters.Temperature,
        };
    }

    private static ISimulationParameters Validated(ISimulationParameters parameters)
    {
        try
        {
            parameters.Validate();
        }
        catch (ArgumentException exception)
        {
            throw new CommandLineUsageException($"Invalid parameters: {exception.Message}");
        }
        return parameters;
    }
}
