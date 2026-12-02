using System.Globalization;
using System.Numerics;
using PengSim.BL.Model.Logger;

namespace PengSim.UI.Session;

/// <summary>
/// Prompt loops shared by the parameter forms. Each prompt shows the answers entered so far
/// and repeats until the input is allowed.
/// </summary>
internal static class FormPrompt
{
    /// <summary>The logging question, listing the choices by number.</summary>
    private const string LoggingLabel = "Log the run: 0 None, 1 Csv, 2 Parquet";

    /// <summary>The interval question, followed by its allowed range.</summary>
    private const string LogIntervalLabel = "Log every Nth step";

    /// <summary>
    /// Asks whether and how the run is logged, by number from 0 to 2, and then which steps are logged, as an
    /// interval from 1 to <paramref name="simulatedSteps"/>. Without a log the interval is not asked and is 1.
    /// Returns null on Escape. Neither answer is part of the parameter code.
    /// </summary>
    public static (LoggingKind Kind, int Interval)? AskLogging(
        ISessionScreen screen, string title, IReadOnlyList<string> entered, int simulatedSteps)
    {
        if (AskParsed(screen, title, entered, LoggingLabel, ParseLoggingKind, "Enter 0, 1 or 2.") is not { } kind)
        {
            return null;
        }

        if (kind == LoggingKind.None)
        {
            return (kind, 1);
        }

        var interval = AskCount(screen, title, [.. entered, $"Logging: {kind}"], LogIntervalLabel, 1, simulatedSteps);
        return interval is { } answer ? (kind, answer) : null;
    }

    /// <summary>
    /// Asks for a whole number from <paramref name="min"/> to <paramref name="max"/>, showing that range
    /// in the prompt. Returns null on Escape.
    /// </summary>
    public static T? AskCount<T>(
        ISessionScreen screen, string title, IReadOnlyList<string> entered, string label, T min, T max)
        where T : struct, INumber<T>
    {
        return Ask<T>(screen, title, entered, $"{label} ({min}–{max})",
            value => value >= min && value <= max, $"Enter a whole number from {min} to {max}.");
    }

    /// <summary>Asks until the input parses as <typeparamref name="T"/> and is allowed. Returns null on Escape.</summary>
    public static T? Ask<T>(
        ISessionScreen screen, string title, IReadOnlyList<string> entered, string label,
        Func<T, bool> isAllowed, string hint)
        where T : struct, IParsable<T>
    {
        return AskParsed(screen, title, entered, label, input => ParseAllowed(input, isAllowed), hint);
    }

    /// <summary>
    /// Asks until <paramref name="parse"/> accepts the trimmed input, and returns its result.
    /// <paramref name="parse"/> returns null for input it rejects. Returns null on Escape.
    /// </summary>
    public static T? AskParsed<T>(
        ISessionScreen screen, string title, IReadOnlyList<string> entered, string label,
        Func<string, T?> parse, string hint)
        where T : struct
    {
        var text = "";
        string? error = null;

        while (true)
        {
            var input = screen.ReadLine(title, entered, label, text, error);
            if (input is null)
            {
                return null;
            }

            if (parse(input.Trim()) is { } value)
            {
                return value;
            }

            text = input;
            error = hint;
        }
    }

    /// <summary>Maps the numbers 0, 1 and 2 to the logging kinds, or returns null for any other input.</summary>
    private static LoggingKind? ParseLoggingKind(string input)
    {
        return input switch
        {
            "0" => LoggingKind.None,
            "1" => LoggingKind.Csv,
            "2" => LoggingKind.Parquet,
            _ => null,
        };
    }

    /// <summary>Parses with the invariant culture and returns the value when it is allowed, or null.</summary>
    private static T? ParseAllowed<T>(string input, Func<T, bool> isAllowed)
        where T : struct, IParsable<T>
    {
        if (T.TryParse(input, CultureInfo.InvariantCulture, out var value) && isAllowed(value))
        {
            return value;
        }

        return null;
    }
}
