using Parquet;
using Parquet.Schema;

namespace PengSim.BL.Model.Logger;

/// <summary>
/// Logs to a new run folder in <c>logs/parquet</c>: one row per step to <c>environment.parquet</c> and one row per
/// penguin and step to <c>penguins.parquet</c>. The base columns keep their types (step as int, ID and position as
/// ushort, weather as double), and the state columns are doubles. Rows are collected in one array per column and
/// both files are written as row groups of the same whole steps.
/// </summary>
internal sealed class ParquetSimulationLogger : ChannelSimulationLogger
{
    /// <summary>
    /// About how many penguin rows a row group holds. Each group holds whole steps, at least one, so the buffers
    /// need roughly 25 MB plus 8 MB per state column.
    /// </summary>
    private const int TargetRowsPerGroup = 1_000_000;

    /// <summary>The folder new run folders are created in, relative to the working directory.</summary>
    private static readonly string LogDirectory = Path.Combine("logs", "parquet");

    /// <summary>The step column of the environment file.</summary>
    private readonly DataField<int> _environmentStepField = new(StepColumn);

    /// <summary>The wind speed column.</summary>
    private readonly DataField<double> _windSpeedField = new(WindSpeedColumn);

    /// <summary>The wind direction column.</summary>
    private readonly DataField<double> _windDirectionField = new(WindDirectionColumn);

    /// <summary>The air temperature column.</summary>
    private readonly DataField<double> _temperatureField = new(TemperatureColumn);

    /// <summary>The step column of the penguins file.</summary>
    private readonly DataField<int> _penguinStepField = new(StepColumn);

    /// <summary>The penguin ID column.</summary>
    private readonly DataField<ushort> _idField = new(IdColumn);

    /// <summary>The row coordinate column.</summary>
    private readonly DataField<ushort> _rowField = new(RowColumn);

    /// <summary>The diagonal coordinate column.</summary>
    private readonly DataField<ushort> _diagonalField = new(DiagonalColumn);

    /// <summary>The penguins' state columns, in <see cref="ChannelSimulationLogger.StateColumns"/> order.</summary>
    private readonly DataField<double>[] _stateFields;

    /// <summary>The environment file.</summary>
    private readonly FileStream _environmentFile;

    /// <summary>Writes the schema, the row groups, and the footer to <see cref="_environmentFile"/>.</summary>
    private readonly ParquetWriter _environmentWriter;

    /// <summary>The penguins file.</summary>
    private readonly FileStream _penguinFile;

    /// <summary>Writes the schema, the row groups, and the footer to <see cref="_penguinFile"/>.</summary>
    private readonly ParquetWriter _penguinWriter;

    /// <summary>The buffered steps of the current row group, one per logged step.</summary>
    private int[] _environmentSteps = [];

    /// <summary>The buffered wind speeds of the current row group.</summary>
    private double[] _windSpeeds = [];

    /// <summary>The buffered wind directions of the current row group.</summary>
    private double[] _windDirections = [];

    /// <summary>The buffered air temperatures of the current row group.</summary>
    private double[] _temperatures = [];

    /// <summary>The buffered steps of the current row group, one per penguin row.</summary>
    private int[] _penguinSteps = [];

    /// <summary>The buffered penguin IDs of the current row group.</summary>
    private ushort[] _ids = [];

    /// <summary>The buffered row coordinates of the current row group.</summary>
    private ushort[] _rows = [];

    /// <summary>The buffered diagonal coordinates of the current row group.</summary>
    private ushort[] _diagonals = [];

    /// <summary>The buffered state values of the current row group, one array per state column.</summary>
    private double[][] _states = [];

    /// <summary>How many steps of the environment buffers are filled.</summary>
    private int _stepCount;

    /// <summary>How many rows of the penguin buffers are filled.</summary>
    private int _rowCount;

    /// <summary>
    /// Creates a new run folder for <paramref name="run"/> and writes the schemas of both files, the penguins
    /// schema ending with <paramref name="stateColumns"/>.
    /// </summary>
    public ParquetSimulationLogger(IReadOnlyList<string> stateColumns, RunDescription run)
        : base(stateColumns, run, LogDirectory)
    {
        _stateFields = stateColumns.Select(column => new DataField<double>(column)).ToArray();
        Field[] environmentFields = [_environmentStepField, _windSpeedField, _windDirectionField, _temperatureField];
        Field[] penguinFields = [_penguinStepField, _idField, _rowField, _diagonalField, .. _stateFields];

        _environmentFile = CreateLogFile(EnvironmentFileName, "parquet");
        _environmentWriter = ParquetWriter.CreateAsync(new ParquetSchema(environmentFields), _environmentFile)
            .GetAwaiter().GetResult();
        _penguinFile = CreateLogFile(PenguinsFileName, "parquet");
        _penguinWriter = ParquetWriter.CreateAsync(new ParquetSchema(penguinFields), _penguinFile)
            .GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    protected override async Task WriteEntryAsync(LogEntry entry)
    {
        var penguinCount = entry.Positions.Count;
        EnsureBuffers(penguinCount);
        BufferEnvironment(entry);
        BufferPenguins(entry);
        if (_rowCount + penguinCount > _penguinSteps.Length)
        {
            await WriteRowGroupsAsync();
        }
    }

    /// <inheritdoc />
    protected override Task FinishAsync()
    {
        return WriteRowGroupsAsync();
    }

    /// <inheritdoc />
    protected override async ValueTask CloseAsync()
    {
        try
        {
            await _environmentWriter.DisposeAsync();
            await _environmentFile.DisposeAsync();
        }
        finally
        {
            await _penguinWriter.DisposeAsync();
            await _penguinFile.DisposeAsync();
        }
    }

    /// <summary>
    /// Allocates the buffers on the first entry, sized for whole steps of <paramref name="penguinCount"/> rows.
    /// </summary>
    private void EnsureBuffers(int penguinCount)
    {
        if (_penguinSteps.Length > 0)
        {
            return;
        }

        var stepsPerGroup = Math.Max(1, TargetRowsPerGroup / penguinCount);
        _environmentSteps = new int[stepsPerGroup];
        _windSpeeds = new double[stepsPerGroup];
        _windDirections = new double[stepsPerGroup];
        _temperatures = new double[stepsPerGroup];

        var capacity = stepsPerGroup * penguinCount;
        _penguinSteps = new int[capacity];
        _ids = new ushort[capacity];
        _rows = new ushort[capacity];
        _diagonals = new ushort[capacity];
        _states = _stateFields.Select(_ => new double[capacity]).ToArray();
    }

    /// <summary>Adds the step and its weather as the next environment row.</summary>
    private void BufferEnvironment(LogEntry entry)
    {
        _environmentSteps[_stepCount] = entry.Step;
        _windSpeeds[_stepCount] = entry.Weather.WindSpeedMetersPerSecond;
        _windDirections[_stepCount] = entry.Weather.WindDirectionDegrees;
        _temperatures[_stepCount] = entry.Weather.TemperatureCelsius;
        _stepCount++;
    }

    /// <summary>Adds one row per penguin of the step.</summary>
    private void BufferPenguins(LogEntry entry)
    {
        var columnCount = StateColumns.Count;
        for (var index = 0; index < entry.Positions.Count; index++)
        {
            var row = _rowCount + index;
            var position = entry.Positions[index];
            _penguinSteps[row] = entry.Step;
            _ids[row] = (ushort)(index + 1);
            _rows[row] = position.R;
            _diagonals[row] = position.Q;
            for (var column = 0; column < columnCount; column++)
            {
                _states[column][row] = entry.States[index * columnCount + column];
            }
        }

        _rowCount += entry.Positions.Count;
    }

    /// <summary>
    /// Writes the buffered steps as one row group to each file and empties the buffers. Does nothing when they are
    /// empty.
    /// </summary>
    private async Task WriteRowGroupsAsync()
    {
        if (_stepCount == 0)
        {
            return;
        }

        using (var environmentGroup = _environmentWriter.CreateRowGroup())
        {
            await WriteColumnAsync(environmentGroup, _environmentStepField, _environmentSteps, _stepCount);
            await WriteColumnAsync(environmentGroup, _windSpeedField, _windSpeeds, _stepCount);
            await WriteColumnAsync(environmentGroup, _windDirectionField, _windDirections, _stepCount);
            await WriteColumnAsync(environmentGroup, _temperatureField, _temperatures, _stepCount);
            environmentGroup.CompleteValidate();
        }

        using (var penguinGroup = _penguinWriter.CreateRowGroup())
        {
            await WriteColumnAsync(penguinGroup, _penguinStepField, _penguinSteps, _rowCount);
            await WriteColumnAsync(penguinGroup, _idField, _ids, _rowCount);
            await WriteColumnAsync(penguinGroup, _rowField, _rows, _rowCount);
            await WriteColumnAsync(penguinGroup, _diagonalField, _diagonals, _rowCount);
            for (var column = 0; column < _stateFields.Length; column++)
            {
                await WriteColumnAsync(penguinGroup, _stateFields[column], _states[column], _rowCount);
            }
            penguinGroup.CompleteValidate();
        }

        _stepCount = 0;
        _rowCount = 0;
    }

    /// <summary>Writes the first <paramref name="count"/> <paramref name="values"/> as the next column of <paramref name="rowGroup"/>.</summary>
    private static async Task WriteColumnAsync<T>(ParquetRowGroupWriter rowGroup, DataField field, T[] values, int count)
        where T : struct
    {
        await rowGroup.WriteAsync(field, new ReadOnlyMemory<T>(values, 0, count));
    }
}
