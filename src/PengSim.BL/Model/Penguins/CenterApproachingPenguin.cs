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

    /// <summary>Ranks its cell and neighbors by distance to the center; on ties it prefers to stay.</summary>
    private IReadOnlyList<PenguinPosition> RankMovesTowardCenterForDemo(StepState state)
    {
        var map = state.Map;
        var here = PositionIn(state);
        var neighbors = new PenguinPosition[6];
        var count = map.GetNeighbors(here, neighbors);

        return neighbors[..count].Append(here)
            .OrderBy(cell => map.Distance(cell, map.Center))
            .ThenBy(cell => cell == here ? 0 : 1)
            .ThenBy(cell => map.SquaredEuclideanDistance(cell, map.Center))
            .ToList();
    }
}
