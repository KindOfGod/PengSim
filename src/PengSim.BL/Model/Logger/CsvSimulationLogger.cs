using System.Globalization;
using System.Text;

namespace PengSim.BL.Model.Logger;

/// <summary>
/// Logs to a new run folder in <c>logs/csv</c>: one comma-separated line per step to <c>environment.csv</c> and one
/// per penguin and step to <c>penguins.csv</c>. Numbers use the invariant culture, so decimals always use a point,
/// and doubles are written in their shortest exact form.
/// </summary>
internal sealed class CsvSimulationLogger : ChannelSimulationLogger
{
    /// <summary>The character between two values of a line.</summary>
    private const char Separator = ',';

    /// <summary>The size of the text buffer in characters, so the file is written in large blocks.</summary>
    private const int BufferSize = 1 << 16;

    /// <summary>Enough characters for any formatted number, including a double in round-trip form.</summary>
    private const int MaxNumberLength = 32;

    /// <summary>The folder new CSV logs are created in, relative to the working directory.</summary>
    private static readonly string LogDirectory = Path.Combine("logs", "csv");

    /// <summary>Writes the lines of the environment file.</summary>
    private readonly StreamWriter _environmentWriter;

    /// <summary>Writes the lines of the penguins file.</summary>
    private readonly StreamWriter _penguinWriter;

    /// <summary>
    /// Creates a new run folder for <paramref name="run"/> and writes the header lines of both files, the penguins
    /// header ending with <paramref name="stateColumns"/>.
    /// </summary>
    public CsvSimulationLogger(IReadOnlyList<string> stateColumns, RunDescription run)
        : base(stateColumns, run, LogDirectory)
    {
        _environmentWriter = CreateWriter(EnvironmentFileName);
        _penguinWriter = CreateWriter(PenguinsFileName);
        _environmentWriter.WriteLine(string.Join(Separator, EnvironmentColumns));
        _penguinWriter.WriteLine(string.Join(Separator, [.. PenguinBaseColumns, .. stateColumns]));
    }

    /// <inheritdoc />
    protected override Task WriteEntryAsync(LogEntry entry)
    {
        WriteEnvironmentLine(entry);
        var stepPrefix = string.Create(CultureInfo.InvariantCulture, $"{entry.Step}{Separator}");
        var columnCount = StateColumns.Count;
        for (var index = 0; index < entry.Positions.Count; index++)
        {
            var position = entry.Positions[index];
            _penguinWriter.Write(stepPrefix);
            WriteNumber(index + 1);
            _penguinWriter.Write(Separator);
            WriteNumber(position.R);
            _penguinWriter.Write(Separator);
            WriteNumber(position.Q);
            foreach (var value in entry.States.AsSpan(index * columnCount, columnCount))
            {
                _penguinWriter.Write(Separator);
                WriteNumber(value);
            }

            _penguinWriter.WriteLine();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override async Task FinishAsync()
    {
        await _environmentWriter.FlushAsync();
        await _penguinWriter.FlushAsync();
    }

    /// <inheritdoc />
    protected override async ValueTask CloseAsync()
    {
        try
        {
            await _environmentWriter.DisposeAsync();
        }
        finally
        {
            await _penguinWriter.DisposeAsync();
        }
    }

    /// <summary>Opens a new CSV file in the run folder with a UTF-8 writer that uses Unix line endings.</summary>
    private StreamWriter CreateWriter(string name)
    {
        return new StreamWriter(CreateLogFile(name, "csv"), new UTF8Encoding(false), BufferSize)
        {
            NewLine = "\n",
        };
    }

    /// <summary>Writes the step and its weather as one line of the environment file.</summary>
    private void WriteEnvironmentLine(LogEntry entry)
    {
        var weather = entry.Weather;
        _environmentWriter.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{entry.Step},{weather.WindSpeedMetersPerSecond},{weather.WindDirectionDegrees},{weather.TemperatureCelsius}"));
    }

    /// <summary>Writes <paramref name="value"/> in the invariant culture without allocating a string.</summary>
    private void WriteNumber<T>(T value)
        where T : ISpanFormattable
    {
        Span<char> buffer = stackalloc char[MaxNumberLength];
        value.TryFormat(buffer, out var length, default, CultureInfo.InvariantCulture);
        _penguinWriter.Write(buffer[..length]);
    }
}
