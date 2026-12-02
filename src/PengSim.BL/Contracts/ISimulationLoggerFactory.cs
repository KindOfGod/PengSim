using PengSim.BL.Model.Logger;

namespace PengSim.BL.Contracts;

/// <summary>Creates simulation loggers of a requested kind.</summary>
public interface ISimulationLoggerFactory
{
    /// <summary>
    /// Creates a logger of <paramref name="kind"/>.
    /// <paramref name="stateColumns"/> are the penguins' <see cref="ILoggable.StateColumns"/>; the logger puts the
    /// step, the weather, the penguin ID, and its position in front of them. <see cref="LoggingKind.Csv"/> and
    /// <see cref="LoggingKind.Parquet"/> create a new file named after the current time, and
    /// <see cref="LoggingKind.None"/> returns a logger that does nothing.
    /// Throws an <see cref="ArgumentOutOfRangeException"/> for an unknown kind.
    /// </summary>
    ISimulationLogger Create(LoggingKind kind, IReadOnlyList<string> stateColumns);
}
