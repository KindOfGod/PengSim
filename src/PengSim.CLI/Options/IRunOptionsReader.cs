using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <summary>Turns the command-line options into the parameters and logging of one run.</summary>
internal interface IRunOptionsReader
{
    /// <summary>
    /// Reads the required <c>--log</c> and <c>--log-interval</c>, and the parameters either from <c>--code</c>, with
    /// optional hyperparameter overrides in <c>--kind</c>, or from one option per parameter. Throws a
    /// <see cref="CommandLineUsageException"/> for missing, unknown, or unreadable options and for invalid parameters.
    /// </summary>
    RunOptions Read(ICommandLineArguments arguments);
}
