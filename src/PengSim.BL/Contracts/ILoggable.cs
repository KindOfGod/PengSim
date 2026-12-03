namespace PengSim.BL.Contracts;

/// <summary>
/// Interface for entities that contain props that should be logged to a file by a logger
/// </summary>
public interface ILoggable
{
    /// <summary>
    /// Gets the names of the state values <see cref="WriteState"/> writes, in that order.
    /// Every penguin of one kind returns the same columns. An empty list means the kind has no state to log.
    /// </summary>
    IReadOnlyList<string> StateColumns { get; }

    /// <summary>
    /// Writes the penguin's current state into <paramref name="values"/>, one value per entry of
    /// <see cref="StateColumns"/> and in the same order. <paramref name="values"/> has exactly
    /// <c>StateColumns.Count</c> entries.
    /// </summary>
    internal void WriteState(Span<double> values);

}