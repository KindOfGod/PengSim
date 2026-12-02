using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>A penguin that steps toward the center of the map whenever a closer cell is free.</summary>
public sealed class CenterApproachingPenguin : IPenguin
{
    /// <inheritdoc />
    public ushort Id { get; }

    /// <inheritdoc />
    /// <remarks>This kind has no state, so it logs no columns.</remarks>
    public IReadOnlyList<string> StateColumns => [];

    /// <summary>Creates a penguin with the given ID, starting at 1.</summary>
    internal CenterApproachingPenguin(ushort id)
    {
        Id = id;
    }

    /// <inheritdoc />
    void ILoggable.WriteState(Span<double> values)
    {
    }

    /// <inheritdoc />
    /// <remarks>The demo rule does not react to the weather yet.</remarks>
    PenguinPosition IPenguin.Move(
        PenguinPosition current, IHexMap map, IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        var center = map.Center;
        var stepsToCenter = map.Distance(current, center);
        var destination = current;
        var shortestSquaredDistance = long.MaxValue;

        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        var neighborCount = map.GetNeighbors(current, neighbors);
        foreach (var neighbor in neighbors[..neighborCount])
        {
            if (map.Distance(neighbor, center) >= stepsToCenter || occupied.Contains(neighbor))
            {
                continue;
            }

            var squaredDistance = map.SquaredEuclideanDistance(neighbor, center);
            if (squaredDistance >= shortestSquaredDistance)
            {
                continue;
            }

            shortestSquaredDistance = squaredDistance;
            destination = neighbor;
        }

        return destination;
    }
}
