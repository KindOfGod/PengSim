using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Logger;

/// <inheritdoc />
public sealed class LoggerFactory : ISimulationLoggerFactory
{
    /// <inheritdoc />
    public ISimulationLogger Create(LoggingKind kind, IReadOnlyList<string> stateColumns)
    {
        return kind switch
        {
            LoggingKind.None => new NullSimulationLogger(),
            LoggingKind.Csv => new CsvSimulationLogger(stateColumns),
            LoggingKind.Parquet => new ParquetSimulationLogger(stateColumns),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown logging kind."),
        };
    }
}
