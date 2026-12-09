namespace PengSim.CLI.Arguments;

/// <inheritdoc />
/// <remarks>
/// Every option is a <c>--name value</c> pair. Values may start with a single dash, such as <c>-20</c>.
/// Giving an option twice, a value without a name, or a name without a value throws a
/// <see cref="CommandLineUsageException"/>.
/// </remarks>
internal sealed class CommandLineArguments : ICommandLineArguments
{
    private const string OptionPrefix = "--";
    private static readonly string[] HelpFlags = ["--help", "-h"];

    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _read = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public bool IsHelpRequested { get; }

    /// <summary>Reads the raw command-line arguments.</summary>
    public CommandLineArguments(IReadOnlyList<string> args)
    {
        IsHelpRequested = args.Any(arg => HelpFlags.Contains(arg, StringComparer.OrdinalIgnoreCase));
        if (IsHelpRequested)
        {
            return;
        }

        for (var index = 0; index < args.Count; index += 2)
        {
            AddPair(args, index);
        }
    }

    /// <inheritdoc />
    public string? GetOptional(string name)
    {
        _read.Add(name);
        return _values.GetValueOrDefault(name);
    }

    /// <inheritdoc />
    public string GetRequired(string name)
    {
        return GetOptional(name) ?? throw new CommandLineUsageException($"The option {OptionPrefix}{name} is required.");
    }

    /// <inheritdoc />
    public void ThrowIfAnyUnread()
    {
        var unread = _values.Keys.Where(name => !_read.Contains(name)).Select(name => OptionPrefix + name).ToArray();
        if (unread.Length > 0)
        {
            throw new CommandLineUsageException(
                $"Unknown or unused options: {string.Join(", ", unread)}. With --code, only --log and --log-interval apply.");
        }
    }

    private void AddPair(IReadOnlyList<string> args, int index)
    {
        var token = args[index];
        if (!token.StartsWith(OptionPrefix, StringComparison.Ordinal) || token.Length == OptionPrefix.Length)
        {
            throw new CommandLineUsageException($"Expected an option such as --steps, but found \"{token}\".");
        }

        if (index + 1 >= args.Count)
        {
            throw new CommandLineUsageException($"The option {token} needs a value.");
        }

        if (!_values.TryAdd(token[OptionPrefix.Length..], args[index + 1]))
        {
            throw new CommandLineUsageException($"The option {token} is given more than once.");
        }
    }
}
