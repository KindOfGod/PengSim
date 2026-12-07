namespace PengSim.BL.Contracts;

/// <summary>
/// Stores one run and applies the operations requested by the simulation engine. Dispose it when the run is
/// replaced or the program ends, so its state log is completely written.
/// </summary>
internal interface ISimulation : IDisposable
{
    /// <summary>True after a thermal penguin exhausts its reserve in a completed minute.</summary>
    bool IsExhausted { get; }

    /// <summary>Gets the position snapshots in iteration order, including initial placement at index zero.</summary>
    IReadOnlyList<ISimulationStep> Frames { get; }

    /// <summary>Gets the validated parameters this run was created from.</summary>
    ISimulationParameters Parameters { get; }

    /// <summary>Gets the penguins in this run by ID, starting at 1.</summary>
    IReadOnlyDictionary<ushort, IPenguin> Penguins { get; }

    /// <summary>
    /// Gets the weather of this run. <see cref="Step"/> uses it for each new frame, and callers can
    /// recompute the weather of any frame from it, because the weather itself is not stored.
    /// </summary>
    IWeatherProvider Weather { get; }

    /// <summary>
    /// Evaluates the weather once. The demo ranks from the start frame and thermal penguins evaluate
    /// their sites against live occupancy. Resolves choices in seeded shuffle order
    /// and records the resulting positions in ID order. Logs the frame and its weather when due.
    /// </summary>
    void Step();

    /// <summary>
    /// Calls <see cref="Step"/> until <see cref="ISimulationParameters.SimulatedSteps"/> steps are recorded.
    /// Steps that were already calculated are kept, so calling it again does nothing.
    /// </summary>
    void Exec();
}
