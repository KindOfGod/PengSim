namespace PengSim.BL.Model.Logger;

/// <summary>The file format a run logs the penguins' state to, if any.</summary>
public enum LoggingKind
{
    /// <summary>Logs nothing.</summary>
    None,

    /// <summary>Logs one text row per penguin and step to a CSV file.</summary>
    Csv,

    /// <summary>Logs the same rows to a columnar Parquet file.</summary>
    Parquet,
}
