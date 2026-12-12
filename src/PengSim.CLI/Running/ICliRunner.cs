using PengSim.CLI.Arguments;

namespace PengSim.CLI.Running;

/// <summary>Runs one logged simulation from the command-line options.</summary>
internal interface ICliRunner
{
    /// <summary>
    /// Reads the run, prints its parameter code, calculates every step with progress on the error stream, and
    /// returns the process exit code 0. Throws a <see cref="CommandLineUsageException"/> for missing, unknown, or
    /// invalid options.
    /// </summary>
    int Run(ICommandLineArguments arguments);
}
