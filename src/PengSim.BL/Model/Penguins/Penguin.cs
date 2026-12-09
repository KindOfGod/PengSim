using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>A penguin with a stable ID and a movement preference rule.</summary>
public abstract class Penguin(ushort id) : IPenguin
{
    /// <inheritdoc />
    public ushort Id { get; } = id;

    /// <inheritdoc />
    public abstract IReadOnlyList<string> StateColumns { get; }

    /// <inheritdoc />
    public abstract void WriteState(Span<double> values);

    /// <inheritdoc />
    DesiredMoves IPenguin.GetDesiredMoves(ISimulationStep start, IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        return RankMoves(start, occupied, weather);
    }

    private protected abstract DesiredMoves RankMoves(
        ISimulationStep start, IReadOnlySet<PenguinPosition> occupied, Weather weather);
}
