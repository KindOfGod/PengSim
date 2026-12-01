using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>A penguin that steps toward the center of the map whenever a closer cell is free.</summary>
public sealed class CenterApproachingPenguin : IPenguin
{
    /// <inheritdoc />
    public ushort Id { get; }

    /// <summary>Creates a penguin with the given ID, starting at 1.</summary>
    internal CenterApproachingPenguin(ushort id)
    {
        Id = id;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Only the Cartesian distance decides. Filtering by hex distance first would stop a penguin whenever
    /// its free neighbors have the same hex distance, even if one of them is closer in straight-line
    /// distance, and the swarm would settle into a hexagon instead of a disc. Requiring a strictly shorter
    /// distance means every move gets closer, so penguins never move back and forth.
    /// The demo rule does not react to the weather.
    /// </remarks>
    PenguinPosition IPenguin.Move(
        PenguinPosition current, IHexMap map, IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        var center = map.Center;
        var destination = current;
        var shortestSquaredDistance = map.SquaredEuclideanDistance(current, center);

        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        var neighborCount = map.GetNeighbors(current, neighbors);
        foreach (var neighbor in neighbors[..neighborCount])
        {
            if (occupied.Contains(neighbor))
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
