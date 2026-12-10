using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Prefers high-scoring local cells, then approaches a visible bird or explores.</summary>
internal sealed class MinimalHuddlePenguin(ushort id, HuddleSettings settings) : Penguin(id), IPreparedPenguin
{
    private const int ScoredRings = 5;
    // The common multiple of 1 through 5 makes all score comparisons exact.
    private const int ScoreScale = 60;
    private readonly int[] _directions = [0, 1, 2, 3, 4, 5];
    private IReadOnlySet<PenguinPosition>? _occupied;

    /// <inheritdoc />
    public override IReadOnlyList<string> StateColumns => [];

    /// <inheritdoc />
    public override void WriteState(Span<double> values)
    {
    }

    /// <inheritdoc />
    void IPreparedPenguin.PrepareMoves(IReadOnlySet<PenguinPosition> occupied, Random random)
    {
        _occupied = occupied;
        random.Shuffle(_directions);
    }

    private protected override DesiredMoves RankMoves(ISimulationStep start, Weather weather)
    {
        var occupied = _occupied ?? throw new InvalidOperationException("Place the penguin before planning.");
        var current = start.Positions[Id - 1];
        Span<PenguinPosition> cells = stackalloc PenguinPosition[7];
        cells[0] = current;
        var count = 1;
        foreach (var direction in _directions)
        {
            if (start.Map.GetCellInDirection(current, direction, 1) is { } cell && !occupied.Contains(cell))
            {
                cells[count++] = cell;
            }
        }

        if (count == 1)
        {
            return (current, null, null, null, null, null, null);
        }
        cells = cells[..count];
        Span<int> scores = stackalloc int[count];
        scores.Clear();
        ScoreLocalCells(start.Map, cells, occupied, weather, scores);
        if (!scores.ContainsAnyExcept(0))
        {
            ScoreFallbackMoves(start, cells, scores);
        }

        // Staying wins a score tie. Equal moves retain the seeded direction order.
        Span<(int NegativeScore, int Index)> ranks = stackalloc (int, int)[count];
        for (var index = 0; index < count; index++)
        {
            ranks[index] = (-scores[index], index);
        }
        ranks.Sort();

        Span<PenguinPosition?> choices = stackalloc PenguinPosition?[7];
        choices.Clear();
        for (var index = 0; index < count; index++)
        {
            choices[index] = cells[ranks[index].Index];
        }
        return (choices[0], choices[1], choices[2], choices[3], choices[4], choices[5], choices[6]);
    }

    private void ScoreLocalCells(IHexMap map, ReadOnlySpan<PenguinPosition> cells,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, Span<int> scores)
    {
        // A bird six steps from the current cell can be five steps from a prospective cell.
        var radius = Math.Min((int)settings.SightRange, ScoredRings + 1);
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * (ScoredRings + 1)];
        for (ushort distance = 1; distance <= radius; distance++)
        {
            var count = map.GetRing(cells[0], distance, ring);
            foreach (var other in ring[..count])
            {
                if (occupied.Contains(other))
                {
                    AddNeighborScores(map, cells, other, weather, scores);
                }
            }
        }
    }

    private void AddNeighborScores(IHexMap map, ReadOnlySpan<PenguinPosition> cells, PenguinPosition other,
        Weather weather, Span<int> scores)
    {
        for (var index = 0; index < cells.Length; index++)
        {
            var distance = map.Distance(cells[index], other);
            if (distance > ScoredRings)
            {
                continue;
            }

            var weight = (int)settings.NeighborWeight;
            if (weather.WindSpeedMetersPerSecond > 0 &&
                map.GetCellInDirection(cells[index], weather.UpwindDirection, (ushort)distance) == other)
            {
                weight += settings.WindWeight;
            }
            scores[index] += weight * (ScoreScale / distance);
        }
    }

    private void ScoreFallbackMoves(ISimulationStep start, ReadOnlySpan<PenguinPosition> cells, Span<int> scores)
    {
        var current = cells[0];
        PenguinPosition? target = null;
        var nearest = (int)settings.SightRange + 1;
        // ID order breaks ties between equally distant visible birds.
        foreach (var other in start.Positions)
        {
            var distance = start.Map.Distance(current, other);
            if (distance > 0 && distance < nearest)
            {
                nearest = distance;
                target = other;
            }
        }
        for (var index = 1; index < cells.Length; index++)
        {
            if (target is null || start.Map.Distance(cells[index], target.Value) < nearest)
            {
                scores[index] = 1;
            }
        }
    }
}
