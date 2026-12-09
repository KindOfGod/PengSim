using PengSim.CLI.Arguments;

namespace PengSim.CLI.Running;

/// <summary>Runs one logged simulation from the command line.</summary>
internal interface ICliRunner
{
    /// <summary>
    /// Prints the help for <c>--help</c>. Otherwise reads the run, calculates every step with progress on the
    /// error stream, and prints the parameter code and timing. Returns the process exit code: 0 on success,
    /// 1 when the options or parameters are invalid.
    /// </summary>
    int Run(ICommandLineArguments arguments);
}
