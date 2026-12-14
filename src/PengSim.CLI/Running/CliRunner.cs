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
    private const int ProgressUpdates = 100;

    /// <inheritdoc />
    public int Run(ICommandLineArguments arguments)
    {
        var options = reader.Read(arguments);
        engine.CreateSimulation(options.Parameters, options.LoggingKind, options.LogInterval);
        PrintRun(options);
        var elapsed = CalculateAllSteps(options.Parameters.SimulatedSteps);
        Console.WriteLine($"Calculated {options.Parameters.SimulatedSteps} steps in {elapsed:hh\\:mm\\:ss\\.fff}.");
        Console.WriteLine($"Finishing the log in logs/{CommandLineArgumentsExtensions.FormatChoice(options.LoggingKind)}/ ...");
        return 0;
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
