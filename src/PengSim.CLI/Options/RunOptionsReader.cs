using System.Globalization;
using System.Numerics;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <inheritdoc />
/// <remarks>
/// The options mirror the fields of the UI's parameter form. The log format is always required, because the
/// command line exists to produce logs. Without <c>--seed</c>, a random seed is chosen before the run starts;
/// the printed parameter code keeps it, so the run can be replayed.
/// </remarks>
/// <param name="codec">Decodes a parameter code given with <c>--code</c>.</param>
/// <param name="environmentParser">Reads the wind and temperature functions.</param>
internal sealed class RunOptionsReader(ISimulationParametersCodec codec, IEnvironmentFunctionSpecParser environmentParser)
    : IRunOptionsReader
{
    private const string DefaultLogInterval = "1";

    /// <inheritdoc />
    public RunOptions Read(ICommandLineArguments arguments)
    {
        var loggingKind = ParseLoggingKind(arguments.GetRequired("log"));
        var logInterval = ParseNumber<int>("log-interval", arguments.GetOptional("log-interval") ?? DefaultLogInterval);
        if (arguments.GetOptional("code") is { } code)
        {
            arguments.ThrowIfAnyUnread();
            return new RunOptions(codec.Decode(code), loggingKind, logInterval);
        }

        var parameters = ReadParameters(arguments);
        arguments.ThrowIfAnyUnread();
        return new RunOptions(parameters, loggingKind, logInterval);
    }

    private ISimulationParameters ReadParameters(ICommandLineArguments arguments)
    {
        return new SimulationParameters
        {
            SideA = ReadNumber<ushort>(arguments, "side-a"),
            SideB = ReadNumber<ushort>(arguments, "side-b"),
            SideC = ReadNumber<ushort>(arguments, "side-c"),
            PenguinPopulation = ReadNumber<ushort>(arguments, "penguins"),
            PenguinDistribution = ReadChoice<PenguinDistribution>(arguments, "distribution"),
            PenguinKind = ReadChoice<PenguinKind>(arguments, "kind"),
            SimulatedSteps = ReadNumber<int>(arguments, "steps"),
            Seed = ReadSeed(arguments),
            WindDirection = ReadEnvironment(arguments, "wind-direction"),
            WindSpeed = ReadEnvironment(arguments, "wind-speed"),
            Temperature = ReadEnvironment(arguments, "temperature"),
        };
    }

    private IEnvironmentFunction ReadEnvironment(ICommandLineArguments arguments, string name)
    {
        return environmentParser.Parse(name, arguments.GetRequired(name));
    }

    /// <summary>Reads <c>--seed</c>, or chooses a random seed before the run starts when it is missing.</summary>
    private static ushort ReadSeed(ICommandLineArguments arguments)
    {
        if (arguments.GetOptional("seed") is not { } seed)
        {
            return (ushort)Random.Shared.Next(ushort.MaxValue + 1);
        }

        return ParseNumber<ushort>("seed", seed);
    }

    private static LoggingKind ParseLoggingKind(string text)
    {
        return text.ToLowerInvariant() switch
        {
            "csv" => LoggingKind.Csv,
            "parquet" => LoggingKind.Parquet,
            _ => throw new CommandLineUsageException($"--log must be csv or parquet, not \"{text}\"."),
        };
    }

    private static T ReadNumber<T>(ICommandLineArguments arguments, string name)
        where T : INumber<T>
    {
        return ParseNumber<T>(name, arguments.GetRequired(name));
    }

    private static T ParseNumber<T>(string name, string text)
        where T : INumber<T>
    {
        if (!T.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            throw new CommandLineUsageException($"--{name} must be a whole number in range, not \"{text}\".");
        }

        return value;
    }

    /// <summary>Reads an enum option by number or name, ignoring case, such as "1" or "huddling".</summary>
    private static TEnum ReadChoice<TEnum>(ICommandLineArguments arguments, string name)
        where TEnum : struct, Enum
    {
        var text = arguments.GetRequired(name);
        if (Enum.TryParse<TEnum>(text, ignoreCase: true, out var value) && Enum.IsDefined(value))
        {
            return value;
        }

        var choices = string.Join(", ", Enum.GetValues<TEnum>().Select(choice => choice.ToString().ToLowerInvariant()));
        throw new CommandLineUsageException($"--{name} must be one of {choices}, not \"{text}\".");
    }
}
