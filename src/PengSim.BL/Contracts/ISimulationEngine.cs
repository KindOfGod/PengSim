using PengSim.BL.Model.Logger;

namespace PengSim.BL.Contracts;

/// <summary>Creates and advances the active simulation and exposes its recorded iterations.</summary>
public interface ISimulationEngine
{
    /// <summary>Maximum number of penguins in one run.</summary>
    const ushort MaxPenguins = ushort.MaxValue;

    /// <summary>Largest Q or R a map cell can have, so A + C - 2 and B + C - 2 must not exceed it.</summary>
    const ushort MaxCoordinate = ushort.MaxValue;

    /// <summary>True when a thermal run stopped because a penguin exhausted its reserve.</summary>
    bool IsExhausted { get; }

    /// <summary>
    /// Gets the active run's read-only position snapshots by iteration number. Index zero holds the
    /// initial placement. Empty before a simulation is created.
    /// </summary>
    IReadOnlyList<ISimulationStep> Iterations { get; }

    /// <summary>Gets the validated parameters of the active run, or null before a simulation is created.</summary>
    ISimulationParameters? Parameters { get; }

    /// <summary>Gets the active run's penguins by ID, starting at 1. Empty before a simulation is created.</summary>
    IReadOnlyDictionary<ushort, IPenguin> Penguins { get; }

    /// <summary>
    /// Gets the active run's weather, or null before a simulation is created. The weather is not stored,
    /// so <see cref="IWeatherProvider.GetWeather"/> recomputes it for any iteration index.
    /// </summary>
    IWeatherProvider? Weather { get; }

    /// <summary>
    /// Validates the parameters, places penguins of <see cref="ISimulationParameters.PenguinKind"/>, and makes
    /// the new simulation current. The previous run is disposed, so its state log is completely written.
    /// <paramref name="loggingKind"/> selects the file format the new run logs to, or
    /// <see cref="LoggingKind.None"/> for no log. Only steps that are a multiple of <paramref name="logInterval"/>
    /// and the last step are logged, so 1 logs every step and 10 logs steps 0, 10, 20, and so on, plus the
    /// last step. Neither is part of the parameters or their code. Throws an
    /// <see cref="ArgumentOutOfRangeException"/> when <paramref name="logInterval"/> is less than 1.
    /// </summary>
    /// <returns>This engine, so calls can be chained.</returns>
    ISimulationEngine CreateSimulation(ISimulationParameters parameters, LoggingKind loggingKind, int logInterval);

    /// <summary>
    /// Decodes a code created by <see cref="ISimulationParametersCodec.Encode"/> and creates the
    /// simulation it describes, like <see cref="CreateSimulation(ISimulationParameters, LoggingKind, int)"/>.
    /// Throws a <see cref="FormatException"/>, <see cref="OverflowException"/>, or
    /// <see cref="ArgumentException"/> when the code is malformed or describes invalid parameters.
    /// </summary>
    /// <returns>This engine, so calls can be chained.</returns>
    ISimulationEngine CreateSimulation(string code, LoggingKind loggingKind, int logInterval);

    /// <summary>
    /// Advances the active simulation by one step and appends its positions to <see cref="Iterations"/>.
    /// Throws an <see cref="InvalidOperationException"/> before a simulation is created.
    /// </summary>
    void Step();

    /// <summary>
    /// Calculates all remaining steps until <see cref="ISimulationParameters.SimulatedSteps"/> steps are recorded.
    /// Throws an <see cref="InvalidOperationException"/> before a simulation is created.
    /// </summary>
    void Exec();
}
