using System.Diagnostics;
using PengSim.BL.Contracts;
using PengSim.CLI.Arguments;
using PengSim.CLI.Options;

namespace PengSim.CLI.Running;

/// <inheritdoc />
/// <param name="reader">Reads the parameters and logging from the options.</param>
/// <param name="engine">Creates and advances the run; it writes the log.</param>
/// <param name="codec">Encodes the parameters, so the printed code replays the run.</param>
internal sealed class CliRunner(IRunOptionsReader reader, ISimulationEngine engine, ISimulationParametersCodec codec)
    : ICliRunner
{
    private const int SuccessExitCode = 0;
    private const int InvalidInputExitCode = 1;
    private const int ProgressUpdates = 100;

    /// <inheritdoc />
    public int Run(ICommandLineArguments arguments)
    {
        if (arguments.IsHelpRequested)
        {
            Console.WriteLine(Usage.Text);
            return SuccessExitCode;
        }

        if (TryCreateRun(arguments) is not { } options)
        {
            return InvalidInputExitCode;
        }

        PrintRun(options);
        var elapsed = CalculateAllSteps(options.Parameters.SimulatedSteps);
        Console.WriteLine($"Calculated {options.Parameters.SimulatedSteps} steps in {elapsed:hh\\:mm\\:ss\\.fff}.");
        Console.WriteLine($"Finishing the log in logs/{options.LoggingKind.ToString().ToLowerInvariant()}/ ...");
        return SuccessExitCode;
    }

    /// <summary>Reads the options and creates the run, or prints why that failed and returns null.</summary>
    private RunOptions? TryCreateRun(ICommandLineArguments arguments)
    {
        try
        {
            var options = reader.Read(arguments);
            engine.CreateSimulation(options.Parameters, options.LoggingKind, options.LogInterval);
            return options;
        }
        catch (CommandLineUsageException exception)
        {
            Console.Error.WriteLine(exception.Message);
            Console.Error.WriteLine("Run with --help to list the options.");
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
        {
            Console.Error.WriteLine($"Invalid parameters: {exception.Message}");
        }

        return null;
    }

    private void PrintRun(RunOptions options)
    {
        var parameters = options.Parameters;
        Console.WriteLine($"Parameter code: {codec.Encode(parameters)}");
        Console.WriteLine($"Seed: {parameters.Seed}, penguins: {parameters.PenguinPopulation} {parameters.PenguinKind}, "
            + $"steps: {parameters.SimulatedSteps}, log: {options.LoggingKind} every {options.LogInterval} step(s)");
    }

    /// <summary>
    /// Calculates every step one at a time. In an interactive terminal it reports the progress in whole percent
    /// on one line of the error stream, so redirected output stays free of progress lines.
    /// </summary>
    private TimeSpan CalculateAllSteps(int totalSteps)
    {
        var showsProgress = !Console.IsErrorRedirected;
        var stopwatch = Stopwatch.StartNew();
        var reportEvery = Math.Max(1, totalSteps / ProgressUpdates);
        for (var step = 1; step <= totalSteps; step++)
        {
            engine.Step();
            if (showsProgress && (step % reportEvery == 0 || step == totalSteps))
            {
                ReportProgress(step, totalSteps, stopwatch.Elapsed);
            }
        }

        if (showsProgress)
        {
            Console.Error.WriteLine();
        }

        return stopwatch.Elapsed;
    }

    private static void ReportProgress(int step, int totalSteps, TimeSpan elapsed)
    {
        Console.Error.Write($"\rStep {step}/{totalSteps} ({100L * step / totalSteps}%), {elapsed:hh\\:mm\\:ss}");
    }
}
