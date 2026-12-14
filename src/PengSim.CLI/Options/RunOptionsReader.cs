using PengSim.BL.Model.Logger;
using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <inheritdoc />
/// <remarks>
/// Unlike the UI, the command line always logs, so the format and the interval are required.
/// </remarks>
/// <param name="parameterReader">Reads the parameters from a code or from one option each.</param>
internal sealed class RunOptionsReader(IParameterOptionsReader parameterReader) : IRunOptionsReader
{
    /// <inheritdoc />
    public RunOptions Read(ICommandLineArguments arguments)
    {
        var loggingKind = ParseLoggingKind(arguments.GetRequired("log"));
        var logInterval = arguments.GetRequiredNumber<int>("log-interval");
        if (logInterval < 1)
        {
            throw new CommandLineUsageException($"--log-interval must be at least 1, not {logInterval}.");
        }

        var parameters = arguments.GetOptional("code") is { } code
            ? parameterReader.Decode(code, arguments)
            : parameterReader.Read(arguments);
        arguments.ThrowIfAnyUnread();
        return new RunOptions(parameters, loggingKind, logInterval);
    }

    private static LoggingKind ParseLoggingKind(string text)
    {
        return text.ToLowerInvariant() switch
        {
            "csv" => LoggingKind.Csv,
            "parquet" => LoggingKind.Parquet,
            _ => throw new CommandLineUsageException($"--log must be csv or parquet, not \"{text}\"."),
        };
    }
}
