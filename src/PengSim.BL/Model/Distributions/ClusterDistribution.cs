using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Distributions;

/// <summary>Fills the cells closest to (m/2, m/2) first, with m = min(MaxQ, MaxR).</summary>
public sealed class ClusterDistribution : IPenguinDistribution
{
    private readonly List<PenguinPosition> _cellsByDistance;
    private int _nextIndex;

    public ClusterDistribution(IHexMap map)
    {
        var middle = (ushort)(Math.Min(map.MaxQ, map.MaxR) / 2);
        var center = new PenguinPosition(middle, middle);

        var cells = new List<PenguinPosition>();
        for (var r = 0; r <= map.MaxR; r++)
        {
            for (var q = 0; q <= map.MaxQ; q++)
            {
                if (map.Contains(q, r))
                {
                    cells.Add(new PenguinPosition((ushort)q, (ushort)r));
                }
            }
        }

        _cellsByDistance = cells.OrderBy(cell => map.SquaredEuclideanDistance(center, cell)).ToList();
    }

    /// <inheritdoc />
    public PenguinPosition Sample()
    {
        var cell = _cellsByDistance[_nextIndex];
        _nextIndex++;
        return cell;
    }
}
