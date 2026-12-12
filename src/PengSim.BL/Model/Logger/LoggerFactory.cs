using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Logger;

/// <inheritdoc />
public sealed class LoggerFactory : ISimulationLoggerFactory
{
    /// <inheritdoc />
    public ISimulationLogger Create(LoggingKind kind, IReadOnlyList<string> stateColumns, RunDescription run)
    {
        return kind switch
        {
            LoggingKind.None => new NullSimulationLogger(),
            LoggingKind.Csv => new CsvSimulationLogger(stateColumns, run),
            LoggingKind.Parquet => new ParquetSimulationLogger(stateColumns, run),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown logging kind."),
        };
    }
}
