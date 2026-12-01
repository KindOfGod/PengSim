using System.Globalization;
using System.Numerics;

namespace PengSim.UI.Session;

/// <summary>
/// Prompt loops shared by the parameter forms. Each prompt shows the answers entered so far
/// and repeats until the input is allowed.
/// </summary>
internal static class FormPrompt
{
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
