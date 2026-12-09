using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>A penguin that steps toward the center of the map whenever a closer cell is free.</summary>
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

    private protected override DesiredMoves RankMoves(
        ISimulationStep start, IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        return RankMovesTowardCenterForDemo(start.Positions[Id - 1], start.Map);
    }

    private static DesiredMoves RankMovesTowardCenterForDemo(PenguinPosition current, IHexMap map)
    {
        Span<PenguinPosition> cells = stackalloc PenguinPosition[7];
        var count = map.GetNeighbors(current, cells[..6]);
        cells[count++] = current;

        var center = map.Center;
        Span<(int Distance, int StayPriority, long SquaredDistance, int Index)> ranks =
            stackalloc (int, int, long, int)[7];
        for (var index = 0; index < count; index++)
        {
            var cell = cells[index];
            var stayPriority = cell == current ? 0 : 1;
            var distance = map.Distance(cell, center);
            ranks[index] = (distance, stayPriority, map.SquaredEuclideanDistance(cell, center), index);
        }

        ranks[..count].Sort();
        Span<PenguinPosition?> choices = stackalloc PenguinPosition?[7];
        choices.Clear();
        for (var index = 0; index < count; index++)
        {
            choices[index] = cells[ranks[index].Index];
        }

        return (choices[0], choices[1], choices[2], choices[3], choices[4], choices[5], choices[6]);
    }
}
