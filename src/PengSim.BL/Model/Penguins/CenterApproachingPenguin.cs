namespace PengSim.BL.Model.Penguins;

/// <summary>A demo penguin that steps toward the center of the map whenever a closer cell is free.</summary>
public sealed class CenterApproachingPenguin : Penguin
{
    /// <inheritdoc />
    public override IReadOnlyList<string> StateColumns => [];

    internal CenterApproachingPenguin(ushort id) : base(id)
    {
    }

    /// <inheritdoc />
    public override void WriteState(Span<double> values)
    {
    }

    private protected override IReadOnlyList<PenguinPosition> RankMoves(StepState state)
    {
        return RankMovesTowardCenterForDemo(state);
    }

    /// <summary>
    /// Ranks the current cell and its neighbors by their hex distance to the center, nearest first.
    /// On equal hex distance the penguin prefers to stay, then the straight-line nearer cell, then the
    /// earlier neighbor. So it only ever moves to a cell that is strictly closer to the center.
    /// </summary>
    private IReadOnlyList<PenguinPosition> RankMovesTowardCenterForDemo(StepState state)
    {
        var map = state.Map;
        var here = PositionIn(state);
        var neighbors = new PenguinPosition[6];
        var count = map.GetNeighbors(here, neighbors);

        // OrderBy is stable, so equally ranked neighbors keep their neighbor order.
        return neighbors[..count].Append(here)
            .OrderBy(cell => map.Distance(cell, map.Center))
            .ThenBy(cell => cell == here ? 0 : 1)
            .ThenBy(cell => map.SquaredEuclideanDistance(cell, map.Center))
            .ToList();
    }
}
