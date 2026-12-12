namespace PengSim.BL.Model.Logger;

/// <summary>The file format a run logs the penguins' state to, if any.</summary>
public enum LoggingKind
{
    /// <summary>Logs nothing.</summary>
    None,

    /// <summary>Logs one text row per step and one per penguin and step to CSV files.</summary>
    Csv,

    /// <summary>Logs the same rows to columnar Parquet files.</summary>
    Parquet,
}
