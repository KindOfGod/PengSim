using System.Collections.ObjectModel;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL;

/// <inheritdoc />
/// <param name="codec">Decodes the parameter codes passed to <see cref="CreateSimulation(string, PenguinKind)"/>.</param>
public sealed class SimulationEngine(ISimulationParametersCodec codec) : ISimulationEngine
{
    /// <summary>The active run, or null before the first call to <see cref="CreateSimulation(ISimulationParameters, PenguinKind)"/>.</summary>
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
    public ISimulationEngine CreateSimulation(ISimulationParameters parameters, PenguinKind penguinKind)
    {
        _simulation = new Simulation(parameters, penguinKind);
        return this;
    }

    /// <inheritdoc />
    public ISimulationEngine CreateSimulation(string code, PenguinKind penguinKind)
    {
        _simulation = new Simulation(codec.Decode(code), penguinKind);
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
