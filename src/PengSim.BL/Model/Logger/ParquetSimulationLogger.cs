using Parquet;
using Parquet.Schema;

namespace PengSim.BL.Model.Logger;

/// <summary>
/// Logs one row per penguin and step to a new Parquet file in <c>logs/parquet</c>. The base columns keep their
/// types (step as int, ID and position as ushort, weather as double), and the state columns are doubles.
/// Rows are collected in one array per column and written as a row group of whole steps.
/// </summary>
internal sealed class ParquetSimulationLogger : ChannelSimulationLogger
{
    /// <summary>
    /// About how many rows a row group holds. Each group holds whole steps, at least one, so the buffers need
    /// roughly 35 MB plus 8 MB per state column.
    /// </summary>
    private const int TargetRowsPerGroup = 1_000_000;

    /// <summary>The folder new Parquet logs are created in, relative to the working directory.</summary>
    private static readonly string LogDirectory = Path.Combine("logs", "parquet");

    /// <summary>The step column.</summary>
    private readonly DataField<int> _stepField = new(StepColumn);

    /// <summary>The wind speed column.</summary>
    private readonly DataField<double> _windSpeedField = new(WindSpeedColumn);

    /// <summary>The wind direction column.</summary>
    private readonly DataField<double> _windDirectionField = new(WindDirectionColumn);

    /// <summary>The air temperature column.</summary>
    private readonly DataField<double> _temperatureField = new(TemperatureColumn);

    /// <summary>The penguin ID column.</summary>
    private readonly DataField<ushort> _idField = new(IdColumn);

    /// <summary>The row coordinate column.</summary>
    private readonly DataField<ushort> _rowField = new(RowColumn);

    /// <summary>The diagonal coordinate column.</summary>
    private readonly DataField<ushort> _diagonalField = new(DiagonalColumn);

    /// <summary>The penguins' state columns, in <see cref="ChannelSimulationLogger.StateColumns"/> order.</summary>
    private readonly DataField<double>[] _stateFields;

    /// <summary>The log file.</summary>
    private readonly FileStream _file;

    /// <summary>Writes the schema, the row groups, and the footer to <see cref="_file"/>.</summary>
    private readonly ParquetWriter _writer;

    /// <summary>The buffered step values of the current row group.</summary>
    private int[] _steps = [];

    /// <summary>The buffered wind speeds of the current row group.</summary>
    private double[] _windSpeeds = [];

    /// <summary>The buffered wind directions of the current row group.</summary>
    private double[] _windDirections = [];

    /// <summary>The buffered air temperatures of the current row group.</summary>
    private double[] _temperatures = [];

    /// <summary>The buffered penguin IDs of the current row group.</summary>
    private ushort[] _ids = [];

    /// <summary>The buffered row coordinates of the current row group.</summary>
    private ushort[] _rows = [];

    /// <summary>The buffered diagonal coordinates of the current row group.</summary>
    private ushort[] _diagonals = [];

    /// <summary>The buffered state values of the current row group, one array per state column.</summary>
    private double[][] _states = [];

    /// <summary>How many rows of the buffers are filled.</summary>
    private int _rowCount;

    /// <summary>Creates a new log file and writes the schema with the base and <paramref name="stateColumns"/>.</summary>
    public ParquetSimulationLogger(IReadOnlyList<string> stateColumns)
        : base(stateColumns)
    {
        _stateFields = stateColumns.Select(column => new DataField<double>(column)).ToArray();
        Field[] fields =
        [
            _stepField, _windSpeedField, _windDirectionField, _temperatureField,
            _idField, _rowField, _diagonalField, .. _stateFields,
        ];

        _file = CreateLogFile(LogDirectory, "parquet");
        _writer = ParquetWriter.CreateAsync(new ParquetSchema(fields), _file).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    protected override async Task WriteEntryAsync(LogEntry entry)
    {
        var penguinCount = entry.Positions.Count;
        EnsureBuffers(penguinCount);

        var columnCount = StateColumns.Count;
        for (var index = 0; index < penguinCount; index++)
        {
            var row = _rowCount + index;
            var position = entry.Positions[index];
            _steps[row] = entry.Step;
            _windSpeeds[row] = entry.Weather.WindSpeedMetersPerSecond;
            _windDirections[row] = entry.Weather.WindDirectionDegrees;
            _temperatures[row] = entry.Weather.TemperatureCelsius;
            _ids[row] = (ushort)(index + 1);
            _rows[row] = position.R;
            _diagonals[row] = position.Q;
            for (var column = 0; column < columnCount; column++)
            {
                _states[column][row] = entry.States[index * columnCount + column];
            }
        }

        _rowCount += penguinCount;
        if (_rowCount + penguinCount > _steps.Length)
        {
            await WriteRowGroupAsync();
        }
    }

    /// <inheritdoc />
    protected override Task FinishAsync()
    {
        return WriteRowGroupAsync();
    }

    /// <inheritdoc />
    protected override async ValueTask CloseAsync()
    {
        await _writer.DisposeAsync();
        await _file.DisposeAsync();
    }

    /// <summary>
    /// Allocates the buffers on the first entry, sized for whole steps of <paramref name="penguinCount"/> rows.
    /// </summary>
    private void EnsureBuffers(int penguinCount)
    {
        if (_steps.Length > 0)
        {
            return;
        }

        var capacity = Math.Max(1, TargetRowsPerGroup / penguinCount) * penguinCount;
        _steps = new int[capacity];
        _windSpeeds = new double[capacity];
        _windDirections = new double[capacity];
        _temperatures = new double[capacity];
        _ids = new ushort[capacity];
        _rows = new ushort[capacity];
        _diagonals = new ushort[capacity];
        _states = _stateFields.Select(_ => new double[capacity]).ToArray();
    }

    /// <summary>Writes the buffered rows as one row group and empties the buffers. Does nothing when they are empty.</summary>
    private async Task WriteRowGroupAsync()
    {
        if (_rowCount == 0)
        {
            return;
        }

        using var rowGroup = _writer.CreateRowGroup();
        await WriteColumnAsync(rowGroup, _stepField, _steps);
        await WriteColumnAsync(rowGroup, _windSpeedField, _windSpeeds);
        await WriteColumnAsync(rowGroup, _windDirectionField, _windDirections);
        await WriteColumnAsync(rowGroup, _temperatureField, _temperatures);
        await WriteColumnAsync(rowGroup, _idField, _ids);
        await WriteColumnAsync(rowGroup, _rowField, _rows);
        await WriteColumnAsync(rowGroup, _diagonalField, _diagonals);
        for (var column = 0; column < _stateFields.Length; column++)
        {
            await WriteColumnAsync(rowGroup, _stateFields[column], _states[column]);
        }

        rowGroup.CompleteValidate();
        _rowCount = 0;
    }

    /// <summary>Writes the filled part of <paramref name="values"/> as the next column of <paramref name="rowGroup"/>.</summary>
    private async Task WriteColumnAsync<T>(ParquetRowGroupWriter rowGroup, DataField field, T[] values)
        where T : struct
    {
        await rowGroup.WriteAsync(field, new ReadOnlyMemory<T>(values, 0, _rowCount));
    }
}
