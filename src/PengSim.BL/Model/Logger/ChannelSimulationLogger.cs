using System.Buffers;
using System.Threading.Channels;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Logger;

/// <summary>
/// Base for loggers that write a file on a background task. <see cref="Log"/> copies the penguins' state on the
/// simulation thread and passes it through a bounded channel; derived classes only write the entries in their
/// file format. A derived constructor opens the file and may write its header. The background task starts with
/// the first logged step or with <see cref="Dispose"/>, so it never runs before the derived constructor finished.
/// </summary>
internal abstract class ChannelSimulationLogger : ISimulationLogger
{
    /// <summary>The column of the step index.</summary>
    protected const string StepColumn = "step";

    /// <summary>The column of the wind speed in meters per second.</summary>
    protected const string WindSpeedColumn = "env_wind_speed";

    /// <summary>The column of the wind direction in degrees.</summary>
    protected const string WindDirectionColumn = "env_wind_dir";

    /// <summary>The column of the air temperature in degrees Celsius.</summary>
    protected const string TemperatureColumn = "env_temp";

    /// <summary>The column of the penguin ID.</summary>
    protected const string IdColumn = "peng_id";

    /// <summary>The column of the penguin's row coordinate R.</summary>
    protected const string RowColumn = "peng_pos_r";

    /// <summary>The column of the penguin's diagonal coordinate Q.</summary>
    protected const string DiagonalColumn = "peng_pos_q";

    /// <summary>How many steps can wait for the writer before <see cref="Log"/> blocks the simulation.</summary>
    private const int ChannelCapacity = 64;

    /// <summary>The decimal places every logged weather and state value is rounded to, in both file formats.</summary>
    private const int LoggedDecimalPlaces = 4;

    /// <summary>The columns every log row starts with, in this order, before the penguins' state columns.</summary>
    protected static readonly IReadOnlyList<string> BaseColumns =
        [StepColumn, WindSpeedColumn, WindDirectionColumn, TemperatureColumn, IdColumn, RowColumn, DiagonalColumn];

    /// <summary>Passes the logged steps from the simulation thread to the background writer.</summary>
    private readonly Channel<LogEntry> _channel = Channel.CreateBounded<LogEntry>(
        new BoundedChannelOptions(ChannelCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = true,
        });

    /// <summary>The background task that writes the file, or null before the first step is logged.</summary>
    private Task? _writerTask;

    /// <summary>Whether <see cref="Dispose"/> was called.</summary>
    private bool _disposed;

    /// <summary>Gets the penguins' state columns, which follow <see cref="BaseColumns"/> in every row.</summary>
    protected IReadOnlyList<string> StateColumns { get; }

    /// <summary>Creates a logger whose rows end with <paramref name="stateColumns"/>.</summary>
    protected ChannelSimulationLogger(IReadOnlyList<string> stateColumns)
    {
        StateColumns = stateColumns;
    }

    /// <inheritdoc />
    public void Log(
        int step,
        Weather weather,
        IReadOnlyList<PenguinPosition> positions,
        IReadOnlyDictionary<ushort, IPenguin> penguins)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureWriterStarted();

        var entry = new LogEntry(step, RoundWeather(weather), positions, CopyStates(penguins));
        if (!_channel.Writer.TryWrite(entry))
        {
            _channel.Writer.WriteAsync(entry).AsTask().GetAwaiter().GetResult();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _channel.Writer.TryComplete();
        EnsureWriterStarted().GetAwaiter().GetResult();
    }

    /// <summary>Writes the rows of one step. Runs on the background task, one entry at a time.</summary>
    protected abstract Task WriteEntryAsync(LogEntry entry);

    /// <summary>Writes everything still buffered after the last entry. Runs only when all entries were written.</summary>
    protected abstract Task FinishAsync();

    /// <summary>Closes the file. Runs last on the background task, also after an error.</summary>
    protected abstract ValueTask CloseAsync();

    /// <summary>
    /// Creates <paramref name="directory"/> if needed and opens a new file named after the current local time,
    /// such as <c>run_2026-12-02_14-30-15-123.csv</c>. Throws an <see cref="IOException"/> when the file exists.
    /// </summary>
    protected static FileStream CreateLogFile(string directory, string extension)
    {
        Directory.CreateDirectory(directory);
        var fileName = $"run_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.{extension}";
        return new FileStream(Path.Combine(directory, fileName), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
    }

    /// <summary>Starts the background writer unless it is already running, and returns its task.</summary>
    private Task EnsureWriterStarted()
    {
        _writerTask ??= Task.Run(WriteAllAsync);
        return _writerTask;
    }

    /// <summary>
    /// Copies the state of all <paramref name="penguins"/> into a pooled array, one row per penguin in ID order,
    /// rounded to <see cref="LoggedDecimalPlaces"/>.
    /// </summary>
    private double[] CopyStates(IReadOnlyDictionary<ushort, IPenguin> penguins)
    {
        var columnCount = StateColumns.Count;
        var states = ArrayPool<double>.Shared.Rent(penguins.Count * columnCount);
        foreach (var (id, penguin) in penguins)
        {
            var row = states.AsSpan((id - 1) * columnCount, columnCount);
            penguin.WriteState(row);
            RoundInPlace(row);
        }

        return states;
    }

    private static Weather RoundWeather(Weather weather)
    {
        return new Weather(
            RoundForLog(weather.WindDirectionDegrees),
            RoundForLog(weather.WindSpeedMetersPerSecond),
            RoundForLog(weather.TemperatureCelsius));
    }

    private static void RoundInPlace(Span<double> values)
    {
        foreach (ref var value in values)
        {
            value = RoundForLog(value);
        }
    }

    private static double RoundForLog(double value)
    {
        return Math.Round(value, LoggedDecimalPlaces);
    }

    /// <summary>
    /// Writes every entry until the channel is completed, then finishes and closes the file. On an error it
    /// completes the channel with the exception, so a waiting or later <see cref="Log"/> call fails instead of
    /// blocking, and <see cref="Dispose"/> rethrows it.
    /// </summary>
    private async Task WriteAllAsync()
    {
        try
        {
            await foreach (var entry in _channel.Reader.ReadAllAsync())
            {
                await WriteEntryAsync(entry);
                ArrayPool<double>.Shared.Return(entry.States);
            }

            await FinishAsync();
        }
        catch (Exception exception)
        {
            _channel.Writer.TryComplete(exception);
            throw;
        }
        finally
        {
            await CloseAsync();
        }
    }
}
