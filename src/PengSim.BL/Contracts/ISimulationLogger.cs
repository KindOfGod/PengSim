using PengSim.BL.Model;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Contracts;

/// <summary>
/// Records the state of every penguin after each step. Writing happens in the background;
/// dispose the logger to wait until every logged step is written and the file is closed.
/// </summary>
public interface ISimulationLogger : IDisposable
{
    /// <summary>
    /// Copies the current state of all <paramref name="penguins"/> after step <paramref name="step"/>
    /// and queues it for writing with the step's <paramref name="weather"/> and <paramref name="positions"/>.
    /// <paramref name="positions"/> must be in ID order and must not change afterwards. Returns before the data
    /// is written, but waits when too many steps are still queued. Fails with the error the background writer
    /// ran into, and throws an <see cref="ObjectDisposedException"/> after <see cref="IDisposable.Dispose"/>.
    /// </summary>
    void Log(
        int step,
        Weather weather,
        IReadOnlyList<PenguinPosition> positions,
        IReadOnlyDictionary<ushort, IPenguin> penguins);
}
