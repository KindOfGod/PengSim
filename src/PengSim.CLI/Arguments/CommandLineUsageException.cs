namespace PengSim.CLI.Arguments;

/// <summary>Reports command-line input that cannot be read, with a message meant for the user.</summary>
internal sealed class CommandLineUsageException(string message) : Exception(message)
{
    /// <summary>The process exit code for input that cannot be read.</summary>
    public const int ExitCode = 1;

    /// <summary>Writes the message and a pointer to the help to the error stream.</summary>
    public void Report()
    {
        Console.Error.WriteLine(Message);
        Console.Error.WriteLine("Run with --help to list the options.");
    }
}
