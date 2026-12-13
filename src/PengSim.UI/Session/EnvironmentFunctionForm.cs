using System.Globalization;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.UI.Session;

/// <inheritdoc />
/// <remarks>
/// The kind is entered by number or name. Value coefficients accept decimals and are rounded to the
/// precision of <see cref="IEnvironmentFunction.ValueScale"/>. Step coefficients are whole numbers within
/// the ranges the function constructors accept, so the factory does not throw. Steps at which something
/// changes are limited to the simulated steps, so the change happens inside the run.
/// Each kind's coefficients are described once in <see cref="CoefficientsByKind"/>, which drives both
/// the prompts and the summary of the answers.
/// </remarks>
/// <param name="factory">Builds the function from the kind and the entered coefficients.</param>
internal sealed class EnvironmentFunctionForm(IEnvironmentFunctionFactory factory) : IEnvironmentFunctionForm
{
    /// <summary>
    /// How many stored units make one unit of the variable, the inverse of <see cref="IEnvironmentFunction.ValueScale"/>.
    /// It is rounded because the inverse of a binary double such as 0.01 is not always an exact whole number.
    /// </summary>
    private static readonly decimal StoredUnitsPerValue = (decimal)Math.Round(1 / IEnvironmentFunction.ValueScale);

    /// <summary>The number of decimal places a value keeps, such as 2 for a scale of 0.01.</summary>
    private static readonly int DecimalPlaces = (int)Math.Round(Math.Log10((double)StoredUnitsPerValue));

    /// <summary>The largest value magnitude whose stored units still fit an <see cref="int"/>.</summary>
    private static readonly decimal MaxValueMagnitude = int.MaxValue / StoredUnitsPerValue;

    /// <summary>The note shown with every value prompt.</summary>
    private static readonly string RoundingNote = $"rounded to {DecimalPlaces} decimals";

    /// <summary>The coefficients of each kind, in the order the kind stores them.</summary>
    private static readonly Dictionary<EnvironmentFunctionKind, Coefficient[]> CoefficientsByKind = new()
    {
        [EnvironmentFunctionKind.Constant] =
        [
            Coefficient.Value("{0}", quantity => $"{quantity.Name} in {quantity.Unit}"),
        ],
        [EnvironmentFunctionKind.Linear] =
        [
            Coefficient.Value("starts at {0}", quantity => $"{quantity.Name} at step 0 in {quantity.Unit}"),
            Coefficient.Value("changes by {0}", quantity => $"Change in {quantity.Unit}, negative to fall"),
            Coefficient.Steps("within {0} steps", "Steps over which the change happens",
                (_, simulatedSteps) => (1, simulatedSteps)),
        ],
        [EnvironmentFunctionKind.Sine] =
        [
            Coefficient.Value("middle {0}", quantity => $"Middle {quantity.Name.ToLowerInvariant()} in {quantity.Unit}"),
            Coefficient.Value("swing {0}", quantity => $"Swing above and below the middle in {quantity.Unit}"),
            Coefficient.Steps("period {0} steps", "Steps per full cycle",
                (_, _) => (MinPeriodSteps, int.MaxValue)),
            Coefficient.Steps("shift {0} steps", "Shift in steps",
                (entered, _) => (0, entered[^1] - 1)),
        ],
        [EnvironmentFunctionKind.Step] =
        [
            Coefficient.Value("{0} before", quantity => $"{quantity.Name} before the switch in {quantity.Unit}"),
            Coefficient.Value("{0} after", quantity => $"{quantity.Name} from the switch on in {quantity.Unit}"),
            Coefficient.Steps("switch at step {0}", "First step with the new value",
                (_, simulatedSteps) => (0, simulatedSteps)),
        ],
    };

    /// <summary>The shortest sine period the function accepts.</summary>
    private const int MinPeriodSteps = 2;

    /// <inheritdoc />
    public IEnvironmentFunction? Read(
        ISessionScreen screen, string title, EnvironmentQuantity quantity, int simulatedSteps,
        IReadOnlyList<string> entered)
    {
        if (AskKind(screen, title, quantity, entered) is not { } kind)
        {
            return null;
        }

        if (quantity.IsFactor && kind == EnvironmentFunctionKind.Constant)
        {
            var value = FormPrompt.AskParsed<int>(screen, title, entered, $"{quantity.Name} (0-2, Enter: 1)",
                input => input.Length == 0 ? Weather.NormalHundredths : ParseFactor(input),
                "Enter a factor from 0 to 2, such as 0.75.");
            return value is { } factor ? factory.Create(kind, [factor]) : null;
        }

        var coefficients = new List<int>();
        foreach (var coefficient in CoefficientsByKind[kind])
        {
            var shown = entered.Append(Describe(quantity, kind, coefficients)).ToArray();
            if (AskCoefficient(screen, title, quantity, coefficient, coefficients, simulatedSteps, shown) is not { } value)
            {
                return null;
            }

            coefficients.Add(value);
        }

        return factory.Create(kind, coefficients);
    }

    /// <inheritdoc />
    public string Describe(EnvironmentQuantity quantity, IEnvironmentFunction function)
    {
        return Describe(quantity, function.Kind, function.Coefficients);
    }

    /// <summary>
    /// Describes the kind and the coefficients entered so far, such as
    /// "Cold strength: sine, middle 1.00 x, swing 0.50 x".
    /// </summary>
    private static string Describe(
        EnvironmentQuantity quantity, EnvironmentFunctionKind kind, IReadOnlyList<int> coefficients)
    {
        var parts = CoefficientsByKind[kind]
            .Zip(coefficients, (coefficient, value) => coefficient.Describe(value, quantity))
            .Prepend(kind.ToString().ToLowerInvariant());
        return $"{quantity.Name}: {string.Join(", ", parts)}";
    }

    /// <summary>Asks for the function kind as a number or a name, such as "2" or "sine".</summary>
    private static EnvironmentFunctionKind? AskKind(
        ISessionScreen screen, string title, EnvironmentQuantity quantity, IReadOnlyList<string> entered)
    {
        var hint = quantity.IsFactor ? " (0-2, normal 1, Enter for constant)" : "";
        return FormPrompt.AskParsed<EnvironmentFunctionKind>(screen, title, entered,
            $"{quantity.Name}{hint}: 0 constant, 1 linear, 2 sine, 3 step",
            input => quantity.IsFactor && input.Length == 0 ? EnvironmentFunctionKind.Constant : ParseKind(input), "Enter 0, 1, 2, or 3, or a name such as sine.");
    }

    /// <summary>Asks for one coefficient, as a rounded value or as a whole number of steps within its range.</summary>
    private static int? AskCoefficient(
        ISessionScreen screen, string title, EnvironmentQuantity quantity, Coefficient coefficient,
        IReadOnlyList<int> enteredCoefficients, int simulatedSteps, IReadOnlyList<string> shown)
    {
        if (coefficient.StepRange is not { } stepRange)
        {
            return FormPrompt.AskParsed(screen, title, shown, $"{coefficient.Label(quantity)} ({RoundingNote})",
                ParseStoredUnits, $"Enter a number such as -12.5. It is {RoundingNote}.");
        }

        var (min, max) = stepRange(enteredCoefficients, simulatedSteps);
        return FormPrompt.AskCount(screen, title, shown, coefficient.Label(quantity), min, max);
    }

    private static int? ParseFactor(string input)
    {
        var value = ParseStoredUnits(input);
        return value is >= 0 and <= Weather.MaximumStrength * Weather.NormalHundredths ? value : null;
    }

    /// <summary>Parses a kind by number or name, ignoring case, or returns null for an unknown kind.</summary>
    private static EnvironmentFunctionKind? ParseKind(string input)
    {
        if (Enum.TryParse<EnvironmentFunctionKind>(input, ignoreCase: true, out var kind) && Enum.IsDefined(kind))
        {
            return kind;
        }

        return null;
    }

    /// <summary>
    /// Parses a decimal with the invariant culture and rounds it to stored units, half away from zero,
    /// so -6.255 becomes -626 at a scale of 0.01. Returns null when the input is not a number or too large
    /// for an <see cref="int"/>.
    /// </summary>
    private static int? ParseStoredUnits(string input)
    {
        if (!decimal.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || Math.Abs(value) > MaxValueMagnitude)
        {
            return null;
        }

        return (int)decimal.Round(value * StoredUnitsPerValue, MidpointRounding.AwayFromZero);
    }

    /// <summary>Formats stored units as the variable's value with its unit, such as "1.00 x".</summary>
    private static string FormatValue(int storedUnits, EnvironmentQuantity quantity)
    {
        var value = storedUnits / StoredUnitsPerValue;
        return $"{value.ToString($"F{DecimalPlaces}", CultureInfo.InvariantCulture)} {quantity.Unit}";
    }

    /// <summary>
    /// One coefficient of a kind: how it is summarized, how it is asked for, and, for step coefficients,
    /// its allowed range from the coefficients entered before it and the simulated steps.
    /// </summary>
    /// <param name="Summary">The summary format, where <c>{0}</c> is the formatted value or step count.</param>
    /// <param name="Label">The prompt for the given variable.</param>
    /// <param name="StepRange">The allowed range of a step coefficient, or null for a value coefficient.</param>
    private sealed record Coefficient(
        string Summary,
        Func<EnvironmentQuantity, string> Label,
        Func<IReadOnlyList<int>, int, (int Min, int Max)>? StepRange)
    {
        /// <summary>Creates a value coefficient, entered as a decimal in the variable's unit.</summary>
        public static Coefficient Value(string summary, Func<EnvironmentQuantity, string> label)
        {
            return new Coefficient(summary, label, null);
        }

        /// <summary>Creates a step coefficient, entered as a whole number within <paramref name="range"/>.</summary>
        public static Coefficient Steps(
            string summary, string label, Func<IReadOnlyList<int>, int, (int Min, int Max)> range)
        {
            return new Coefficient(summary, _ => label, range);
        }

        /// <summary>Formats the entered value for the summary of the answers.</summary>
        public string Describe(int value, EnvironmentQuantity quantity)
        {
            var formatted = StepRange is null
                ? FormatValue(value, quantity)
                : value.ToString(CultureInfo.InvariantCulture);
            return string.Format(CultureInfo.InvariantCulture, Summary, formatted);
        }
    }
}
