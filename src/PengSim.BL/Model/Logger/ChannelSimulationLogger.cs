using System.Buffers;
using System.Threading.Channels;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Logger;

/// <summary>
/// Base for loggers that write a run folder on a background task. The constructor creates
/// <c>run_&lt;local time&gt;</c> with a <c>replay.txt</c> describing the run. Derived classes open
/// <see cref="EnvironmentFileName"/> and <see cref="PenguinsFileName"/> in it and write the entries in their file
/// format. <see cref="Log"/> copies the penguins' state on the simulation thread and passes it through a bounded
/// channel. The background task starts with the first logged step or with <see cref="Dispose"/>, so it never runs
/// before the derived constructor finished.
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

    /// <summary>The name of the file with one row per logged step, without its extension.</summary>
    protected const string EnvironmentFileName = "environment";

    /// <summary>The name of the file with one row per penguin and logged step, without its extension.</summary>
    protected const string PenguinsFileName = "penguins";

    /// <summary>The name of the file that describes the run and holds its parameter code.</summary>
    private const string ReplayFileName = "replay.txt";

    /// <summary>How many steps can wait for the writer before <see cref="Log"/> blocks the simulation.</summary>
    private const int ChannelCapacity = 64;

    /// <summary>The columns of the environment file, in this order.</summary>
    protected static readonly IReadOnlyList<string> EnvironmentColumns =
        [StepColumn, WindSpeedColumn, WindDirectionColumn, TemperatureColumn];

    /// <summary>The columns every penguin row starts with, in this order, before the penguins' state columns.</summary>
    protected static readonly IReadOnlyList<string> PenguinBaseColumns = [StepColumn, IdColumn, RowColumn, DiagonalColumn];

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

    /// <summary>Gets the penguins' state columns, which follow <see cref="PenguinBaseColumns"/> in every penguin row.</summary>
    protected IReadOnlyList<string> StateColumns { get; }

    /// <summary>Gets the run folder the derived class writes its files to.</summary>
    protected string RunDirectory { get; }

    /// <summary>
    /// Creates a new run folder in <paramref name="logDirectory"/>, writes <paramref name="run"/> to its
    /// <c>replay.txt</c>, and ends every penguin row with <paramref name="stateColumns"/>. Throws an
    /// <see cref="IOException"/> when the folder exists.
    /// </summary>
    protected ChannelSimulationLogger(IReadOnlyList<string> stateColumns, RunDescription run, string logDirectory)
    {
        StateColumns = stateColumns;
        RunDirectory = CreateRunDirectory(logDirectory);
        File.WriteAllLines(Path.Combine(RunDirectory, ReplayFileName), run.ToLines());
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

        var entry = new LogEntry(step, weather, positions, CopyStates(penguins));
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

    /// <summary>Opens the new file <paramref name="name"/>.<paramref name="extension"/> in the run folder.</summary>
    protected FileStream CreateLogFile(string name, string extension)
    {
        var path = Path.Combine(RunDirectory, $"{name}.{extension}");
        return new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
    }

    /// <summary>
    /// Creates a folder in <paramref name="logDirectory"/> named after the current local time, such as
    /// <c>run_2026-12-02_14-30-15-123</c>, and returns its path. Throws an <see cref="IOException"/> when it exists.
    /// </summary>
    private static string CreateRunDirectory(string logDirectory)
    {
        var path = Path.Combine(logDirectory, $"run_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}");
        if (Directory.Exists(path))
        {
            throw new IOException($"The log folder {path} already exists.");
        }

        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>Starts the background writer unless it is already running, and returns its task.</summary>
    private Task EnsureWriterStarted()
    {
        _writerTask ??= Task.Run(WriteAllAsync);
        return _writerTask;
    }

    /// <summary>
    /// Copies the state of all <paramref name="penguins"/> into a pooled array, one row per penguin in ID order.
    /// </summary>
    private double[] CopyStates(IReadOnlyDictionary<ushort, IPenguin> penguins)
    {
        var columnCount = StateColumns.Count;
        var states = ArrayPool<double>.Shared.Rent(penguins.Count * columnCount);
        foreach (var (id, penguin) in penguins)
        {
            penguin.WriteState(states.AsSpan((id - 1) * columnCount, columnCount));
        }

        return states;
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
