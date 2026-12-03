using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Logger;

/// <summary>A logger for <see cref="LoggingKind.None"/> that discards every step.</summary>
internal sealed class NullSimulationLogger : ISimulationLogger
{
    /// <inheritdoc />
    public void Log(
        int step,
        Weather weather,
        IReadOnlyList<PenguinPosition> positions,
        IReadOnlyDictionary<ushort, IPenguin> penguins)
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
