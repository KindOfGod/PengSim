using System.Globalization;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <inheritdoc />
/// <remarks>
/// Every coefficient of the kind must be given, in the order the kind stores them. Values are rounded half away
/// from zero to the precision of <see cref="IEnvironmentFunction.ValueScale"/>, like the UI's form.
/// </remarks>
/// <param name="factory">Builds the function from the kind and the parsed coefficients.</param>
internal sealed class EnvironmentFunctionSpecParser(IEnvironmentFunctionFactory factory) : IEnvironmentFunctionSpecParser
{
    private const char KindSeparator = ':';
    private const char CoefficientSeparator = ',';

    /// <summary>How many stored units make one unit of the variable, the inverse of the value scale.</summary>
    private static readonly decimal StoredUnitsPerValue = (decimal)Math.Round(1 / IEnvironmentFunction.ValueScale);

    /// <summary>Whether each coefficient of a kind is a value (true) or a number of steps (false), in stored order.</summary>
    private static readonly Dictionary<EnvironmentFunctionKind, bool[]> IsValueByKind = new()
    {
        [EnvironmentFunctionKind.Constant] = [true],
        [EnvironmentFunctionKind.Linear] = [true, true, false],
        [EnvironmentFunctionKind.Sine] = [true, true, false, false],
        [EnvironmentFunctionKind.Step] = [true, true, false],
    };

    /// <inheritdoc />
    public IEnvironmentFunction Parse(string optionName, string spec)
    {
        var parts = spec.Split(KindSeparator, 2);
        var kind = ParseKind(optionName, parts[0]);
        var texts = parts.Length > 1 ? parts[1].Split(CoefficientSeparator) : [];
        var isValue = IsValueByKind[kind];
        if (texts.Length != isValue.Length)
        {
            throw new CommandLineUsageException(
                $"--{optionName}: {kind.ToString().ToLowerInvariant()} needs {isValue.Length} coefficient(s), not {texts.Length}.");
        }

        var coefficients = texts.Select((text, index) => ParseCoefficient(optionName, text, isValue[index])).ToArray();
        return CreateFunction(optionName, kind, coefficients);
    }

    private IEnvironmentFunction CreateFunction(string optionName, EnvironmentFunctionKind kind, int[] coefficients)
    {
        try
        {
            return factory.Create(kind, coefficients);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new CommandLineUsageException($"--{optionName}: {exception.Message}");
        }
    }

    private static EnvironmentFunctionKind ParseKind(string optionName, string text)
    {
        if (Enum.TryParse<EnvironmentFunctionKind>(text, ignoreCase: true, out var kind) && Enum.IsDefined(kind))
        {
            return kind;
        }

        throw new CommandLineUsageException(
            $"--{optionName} must start with constant, linear, sine, or step, not \"{text}\".");
    }

    private static int ParseCoefficient(string optionName, string text, bool isValue)
    {
        if (isValue)
        {
            return ParseStoredUnits(optionName, text);
        }

        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var steps))
        {
            return steps;
        }

        throw new CommandLineUsageException($"--{optionName}: \"{text}\" must be a whole number of steps.");
    }

    /// <summary>Parses a decimal in the variable's unit and rounds it to stored units, such as -12.5 to -1250.</summary>
    private static int ParseStoredUnits(string optionName, string text)
    {
        if (!decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || Math.Abs(value) > int.MaxValue / StoredUnitsPerValue)
        {
            throw new CommandLineUsageException($"--{optionName}: \"{text}\" must be a number such as -12.5.");
        }

        return (int)decimal.Round(value * StoredUnitsPerValue, MidpointRounding.AwayFromZero);
    }
}
