using System.Collections.ObjectModel;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Logger;

namespace PengSim.BL;

/// <inheritdoc />
/// <remarks>
/// Disposing the engine disposes the active run, so its state log is completely written. Autofac does this
/// when the container that created the engine is disposed.
/// </remarks>
/// <param name="codec">Decodes the parameter codes passed to <see cref="CreateSimulation(string, LoggingKind, int)"/>.</param>
/// <param name="penguinFactory">Creates the penguins of each new run.</param>
/// <param name="distributionFactory">Creates the start distribution of each new run.</param>
/// <param name="loggerFactory">Creates the logger of each new run.</param>
public sealed class SimulationEngine(
    ISimulationParametersCodec codec,
    IPenguinFactory penguinFactory,
    IPenguinDistributionFactory distributionFactory,
    ISimulationLoggerFactory loggerFactory) : ISimulationEngine, IDisposable
{
    /// <summary>The active run, or null before the first call to <see cref="CreateSimulation(ISimulationParameters, LoggingKind, int)"/>.</summary>
    private ISimulation? _simulation;

    /// <inheritdoc />
    public bool IsExhausted => _simulation?.IsExhausted == true;

    /// <inheritdoc />
    public IReadOnlyList<ISimulationStep> Iterations => _simulation?.Frames ?? Array.Empty<ISimulationStep>();

    /// <inheritdoc />
    public ISimulationParameters? Parameters => _simulation?.Parameters;

    /// <inheritdoc />
    public IReadOnlyDictionary<ushort, IPenguin> Penguins =>
        _simulation?.Penguins ?? ReadOnlyDictionary<ushort, IPenguin>.Empty;

    /// <inheritdoc />
    public IWeatherProvider? Weather => _simulation?.Weather;

    /// <inheritdoc />
    public ISimulationEngine CreateSimulation(ISimulationParameters parameters, LoggingKind loggingKind, int logInterval)
    {
        ReplaceSimulation(CreateRun(parameters, loggingKind, logInterval));
        return this;
    }

    /// <inheritdoc />
    public ISimulationEngine CreateSimulation(string code, LoggingKind loggingKind, int logInterval)
    {
        ReplaceSimulation(CreateRun(codec.Decode(code), loggingKind, logInterval));
        return this;
    }

    /// <inheritdoc />
    public void Step()
    {
        GetActiveSimulation().Step();
    }

    /// <inheritdoc />
    public void Exec()
    {
        GetActiveSimulation().Exec();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _simulation?.Dispose();
        _simulation = null;
    }

    /// <summary>
    /// Validates the parameters, then creates the run's map, its shared random source seeded from the parameters,
    /// and its start distribution, and hands them to a new run. Throws an <see cref="ArgumentException"/> when the
    /// parameters are invalid or <paramref name="logInterval"/> is less than 1.
    /// </summary>
    private Simulation CreateRun(ISimulationParameters parameters, LoggingKind loggingKind, int logInterval)
    {
        parameters.Validate();
        ArgumentOutOfRangeException.ThrowIfLessThan(logInterval, 1);
        var map = new HexMap(parameters.SideA, parameters.SideB, parameters.SideC);
        var random = new Random(parameters.Seed);
        var distribution = distributionFactory.Create(parameters.PenguinDistribution, map, random, parameters.InitialMargin);
        return new Simulation(
            parameters, map, random, distribution, penguinFactory, loggerFactory, loggingKind, logInterval);
    }

    /// <summary>
    /// Disposes the active run and makes <paramref name="next"/> current. The new run is created before this
    /// call, so invalid parameters keep the active run usable.
    /// </summary>
    private void ReplaceSimulation(ISimulation next)
    {
        _simulation?.Dispose();
        _simulation = next;
    }

    /// <summary>Returns the active run, or throws when no simulation was created yet.</summary>
    private ISimulation GetActiveSimulation()
    {
        if (_simulation is null)
        {
            throw new InvalidOperationException("Simulation was not created yet.");
        }

        return _simulation;
    }
}
