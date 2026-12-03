using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Logger;

/// <summary>The data of one logged step, passed from the simulation thread to the background writer.</summary>
/// <param name="Step">The index of the step the data belongs to.</param>
/// <param name="Weather">The weather of the step, the same for every penguin.</param>
/// <param name="Positions">
/// The positions after the step in ID order, with ID 1 at index 0. The simulation never changes a recorded
/// frame, so the writer reads them without a copy.
/// </param>
/// <param name="States">
/// The penguins' state values, one row of <c>StateColumns.Count</c> values per penguin in ID order.
/// The array comes from <see cref="System.Buffers.ArrayPool{T}.Shared"/> and can be longer than needed;
/// only the first <c>Positions.Count × StateColumns.Count</c> values are valid.
/// </param>
internal readonly record struct LogEntry(
    int Step,
    Weather Weather,
    IReadOnlyList<PenguinPosition> Positions,
    double[] States);
