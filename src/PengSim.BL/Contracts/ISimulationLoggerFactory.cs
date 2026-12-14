using PengSim.BL.Model.Logger;

namespace PengSim.BL.Contracts;

/// <summary>Creates simulation loggers of a requested kind.</summary>
public interface ISimulationLoggerFactory
{
    /// <summary>
    /// Creates a logger of <paramref name="kind"/>. <see cref="LoggingKind.Csv"/> and
    /// <see cref="LoggingKind.Parquet"/> create a new folder named after the current time with three files:
    /// <c>replay.txt</c> describes <paramref name="run"/>, <c>environment</c> holds the step and its weather, and
    /// <c>penguins</c> holds the step, the penguin ID, its position, and <paramref name="stateColumns"/>, the
    /// penguins' <see cref="ILoggable.StateColumns"/>. <see cref="LoggingKind.None"/> returns a logger that does
    /// nothing.
    /// Throws an <see cref="ArgumentOutOfRangeException"/> for an unknown kind.
    /// </summary>
    ISimulationLogger Create(LoggingKind kind, IReadOnlyList<string> stateColumns, RunDescription run);
}
