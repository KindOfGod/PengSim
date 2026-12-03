using System.Globalization;
using System.Text;

namespace PengSim.BL.Model.Logger;

/// <summary>
/// Logs one comma-separated line per penguin and step to a new file in <c>logs/csv</c>. Numbers use the
/// invariant culture, so decimals always use a point, and doubles are written in their shortest exact form.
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

    /// <summary>Writes the lines to the log file.</summary>
    private readonly StreamWriter _writer;

    /// <summary>Creates a new log file and writes the header line with the base and <paramref name="stateColumns"/>.</summary>
    public CsvSimulationLogger(IReadOnlyList<string> stateColumns)
        : base(stateColumns)
    {
        _writer = new StreamWriter(CreateLogFile(LogDirectory, "csv"), new UTF8Encoding(false), BufferSize)
        {
            NewLine = "\n",
        };
        _writer.WriteLine(string.Join(Separator, [.. BaseColumns, .. stateColumns]));
    }

    /// <inheritdoc />
    protected override Task WriteEntryAsync(LogEntry entry)
    {
        var stepPrefix = FormatStepPrefix(entry);
        var columnCount = StateColumns.Count;
        for (var index = 0; index < entry.Positions.Count; index++)
        {
            var position = entry.Positions[index];
            _writer.Write(stepPrefix);
            WriteNumber(index + 1);
            _writer.Write(Separator);
            WriteNumber(position.R);
            _writer.Write(Separator);
            WriteNumber(position.Q);
            foreach (var value in entry.States.AsSpan(index * columnCount, columnCount))
            {
                _writer.Write(Separator);
                WriteNumber(value);
            }

            _writer.WriteLine();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override Task FinishAsync()
    {
        return _writer.FlushAsync();
    }

    /// <inheritdoc />
    protected override ValueTask CloseAsync()
    {
        return _writer.DisposeAsync();
    }

    /// <summary>
    /// Formats the values every line of the step starts with, the step and its weather, followed by a separator.
    /// It is formatted once per step instead of once per penguin.
    /// </summary>
    private static string FormatStepPrefix(LogEntry entry)
    {
        var weather = entry.Weather;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{entry.Step},{weather.WindSpeedMetersPerSecond},{weather.WindDirectionDegrees},{weather.TemperatureCelsius},");
    }

    /// <summary>Writes <paramref name="value"/> in the invariant culture without allocating a string.</summary>
    private void WriteNumber<T>(T value)
        where T : ISpanFormattable
    {
        Span<char> buffer = stackalloc char[MaxNumberLength];
        value.TryFormat(buffer, out var length, default, CultureInfo.InvariantCulture);
        _writer.Write(buffer[..length]);
    }
}
