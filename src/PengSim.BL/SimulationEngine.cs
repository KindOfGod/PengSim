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
/// <param name="loggerFactory">Creates the logger of each new run.</param>
public sealed class SimulationEngine(
    ISimulationParametersCodec codec,
    IPenguinFactory penguinFactory,
    ISimulationLoggerFactory loggerFactory) : ISimulationEngine, IDisposable
{
    /// <summary>The active run, or null before the first call to <see cref="CreateSimulation(ISimulationParameters, LoggingKind, int)"/>.</summary>
    private ISimulation? _simulation;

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
        ReplaceSimulation(new Simulation(parameters, penguinFactory, loggerFactory, loggingKind, logInterval));
        return this;
    }

    /// <inheritdoc />
    public ISimulationEngine CreateSimulation(string code, LoggingKind loggingKind, int logInterval)
    {
        ReplaceSimulation(
            new Simulation(codec.Decode(code), penguinFactory, loggerFactory, loggingKind, logInterval));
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
