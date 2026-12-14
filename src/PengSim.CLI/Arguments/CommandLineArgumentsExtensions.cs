using System.Globalization;
using System.Numerics;

namespace PengSim.CLI.Arguments;

/// <summary>Reads typed option values and reports unreadable ones with the option's name.</summary>
internal static class CommandLineArgumentsExtensions
{
    /// <summary>Reads a required whole number. Throws a <see cref="CommandLineUsageException"/> when it is missing or out of range.</summary>
    public static T GetRequiredNumber<T>(this ICommandLineArguments arguments, string name)
        where T : struct, INumber<T>
    {
        return ParseNumber<T>(name, arguments.GetRequired(name));
    }

    /// <summary>Reads an optional whole number, or null when it was not given.</summary>
    public static T? GetOptionalNumber<T>(this ICommandLineArguments arguments, string name)
        where T : struct, INumber<T>
    {
        return arguments.GetOptional(name) is { } text ? ParseNumber<T>(name, text) : null;
    }

    /// <summary>Reads a required enum value by name or number, ignoring case, such as "csv" or "1".</summary>
    public static TEnum GetRequiredChoice<TEnum>(this ICommandLineArguments arguments, string name)
        where TEnum : struct, Enum
    {
        var text = arguments.GetRequired(name);
        if (Enum.TryParse<TEnum>(text, ignoreCase: true, out var value) && Enum.IsDefined(value))
        {
            return value;
        }

        var choices = string.Join(", ", Enum.GetValues<TEnum>().Select(FormatChoice));
        throw new CommandLineUsageException($"--{name} must be one of {choices}, not \"{text}\".");
    }

    /// <summary>Formats an enum value the way the options accept it, in lower case.</summary>
    public static string FormatChoice<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        return value.ToString().ToLowerInvariant();
    }

    private static T ParseNumber<T>(string name, string text)
        where T : struct, INumber<T>
    {
        if (!T.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            throw new CommandLineUsageException($"--{name} must be a whole number in range, not \"{text}\".");
        }

        return value;
    }
}
