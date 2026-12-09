using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <summary>Turns the command-line options into the parameters and logging of one run.</summary>
internal interface IRunOptionsReader
{
    /// <summary>
    /// Reads the run from <paramref name="arguments"/>, either from a parameter code or from one option per
    /// parameter. Throws a <see cref="CommandLineUsageException"/> for missing, unknown, or unreadable options,
    /// and the codec's exceptions for an invalid code. The parameters are validated later, when the run is created.
    /// </summary>
    RunOptions Read(ICommandLineArguments arguments);
}
