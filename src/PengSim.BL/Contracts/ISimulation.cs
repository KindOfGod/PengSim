namespace PengSim.BL.Contracts;

/// <summary>Stores one run and applies the operations requested by the simulation engine.</summary>
internal interface ISimulation
{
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
    /// Evaluates the weather once and ranks each penguin's choices in parallel from the same
    /// start frame. Resolves the choices in seeded shuffle order against the current occupancy
    /// and records the resulting positions in ID order.
    /// </summary>
    void Step();

    /// <summary>
    /// Calls <see cref="Step"/> until <see cref="ISimulationParameters.SimulatedSteps"/> steps are recorded.
    /// Steps that were already calculated are kept, so calling it again does nothing.
    /// </summary>
    void Exec();
}
