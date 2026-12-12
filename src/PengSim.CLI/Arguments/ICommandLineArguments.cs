namespace PengSim.CLI.Arguments;

/// <summary>The options given on the command line, read by name without the leading dashes.</summary>
internal interface ICommandLineArguments
{
    /// <summary>Gets whether <c>--help</c> or <c>-h</c> was given.</summary>
    bool IsHelpRequested { get; }

    /// <summary>Returns the value of the option, or null when it was not given. Marks the option as read.</summary>
    string? GetOptional(string name);

    /// <summary>
    /// Returns the value of the option. Marks the option as read. Throws a <see cref="CommandLineUsageException"/>
    /// when it was not given.
    /// </summary>
    string GetRequired(string name);

    /// <summary>
    /// Throws a <see cref="CommandLineUsageException"/> naming every given option that was never read, so typos
    /// and options that do not apply are reported instead of silently ignored.
    /// </summary>
    void ThrowIfAnyUnread();
}
