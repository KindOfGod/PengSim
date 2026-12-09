namespace PengSim.CLI.Arguments;

/// <summary>Reports command-line input that cannot be read, with a message meant for the user.</summary>
internal sealed class CommandLineUsageException(string message) : Exception(message);
