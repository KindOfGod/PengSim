using System.Globalization;
using PengSim.BL.Model.Penguins;
using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <inheritdoc />
/// <remarks>
/// The kind is read by name or number, ignoring case. Each kind takes up to its own number of hyperparameters, in
/// the order of <see cref="HuddleHyperparameters.Names"/>.
/// </remarks>
internal sealed class KindOption : IKindOption
{
    private const string OptionName = "kind";
    private const char Separator = ',';

    /// <inheritdoc />
    public KindSelection? Read(ICommandLineArguments arguments)
    {
        if (arguments.GetOptional(OptionName) is not { } text)
        {
            return null;
        }

        var parts = text.Split(Separator);
        var kind = ParseKind(parts[0]);
        var values = parts[1..];
        var allowed = kind.HyperparameterCount();
        if (values.Length > allowed)
        {
            throw new CommandLineUsageException(
                $"--{OptionName} {FormatKind(kind)} takes at most {allowed} hyperparameter(s)"
                + (allowed > 0 ? $": {string.Join(", ", HuddleHyperparameters.Names.Take(allowed))}." : "."));
        }

        return new KindSelection(kind, values.Select((value, index) => ParseValue(value, HuddleHyperparameters.Names[index])).ToArray());
    }

    private static PenguinKind ParseKind(string text)
    {
        if (Enum.TryParse<PenguinKind>(text, ignoreCase: true, out var kind) && Enum.IsDefined(kind))
        {
            return kind;
        }

        var choices = string.Join(", ", Enum.GetValues<PenguinKind>().Select(FormatKind));
        throw new CommandLineUsageException($"--{OptionName} must start with one of {choices}, not \"{text}\".");
    }

    private static ushort ParseValue(string text, string name)
    {
        if (ushort.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        throw new CommandLineUsageException($"--{OptionName}: {name} must be a whole number from 0 to 65535, not \"{text}\".");
    }

    private static string FormatKind(PenguinKind kind)
    {
        return CommandLineArgumentsExtensions.FormatChoice(kind);
    }
}
