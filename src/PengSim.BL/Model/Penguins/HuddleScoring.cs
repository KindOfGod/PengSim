using System.Collections.Concurrent;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Scores local fields and shared shelter targets for one frozen step.</summary>
internal static class HuddleScoring
{
    /// <summary>The number of rings around a cell that contribute to its score.</summary>
    public const int Rings = 5;

    /// <summary>Each flank counts as one part and the front counts as four.</summary>
    public const int FrontParts = 4;
    private const int WindParts = FrontParts + 2;

    /// <summary>Scale each part by a multiple of all five distances so quarter weights stay exact.</summary>
    public const int Scale = 60 * FrontParts;

    /// <summary>Share the full target score and remove the observer's contribution as it vacates its cell.</summary>
    public static int TargetScore(HuddleHyperparameters weights, ShelterContext context, PenguinPosition cell,
        ConcurrentDictionary<PenguinPosition, int> scores)
    {
        var score = scores.GetOrAdd(cell, static (target, state) =>
        {
            var (settings, step) = state;
            return FieldScore(settings, step.Map, target, null, step.Occupied, step.Weather);
        }, (weights, context));

        var distance = context.Map.Distance(cell, context.Current);
        if (distance == 0 || distance > Rings || distance > weights.SightRange)
        {
            return score;
        }

        var wind = context.Weather.WindSpeedMetersPerSecond > 0
            ? context.Map.GetRingTriplet(cell, context.Weather.UpwindDirection, (ushort)distance)
            : default;
        return score - OccupancyDelta(weights, context.Current, wind) * (Scale / FrontParts / distance);
    }

    /// <summary>
    /// Scores a cell over the weighted rings within sight: +w/d for an occupied slot and −w/d for an empty or
    /// off-map one, with w the neighbor weight, plus ± wind weight/d upwind and a quarter of that on either side. A null observer scores the full target rings.
    /// </summary>
    public static int FieldScore(HuddleHyperparameters hyperparameters, IHexMap map, PenguinPosition cell, PenguinPosition? observer,
        IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        var score = EmptyScore(hyperparameters, weather);
        var windy = weather.WindSpeedMetersPerSecond > 0;
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * Rings];
        for (ushort distance = 1; distance <= Math.Min((int)hyperparameters.SightRange, Rings); distance++)
        {
            var count = map.GetRing(cell, distance, ring);
            var wind = windy ? map.GetRingTriplet(cell, weather.UpwindDirection, distance) : default;
            var sum = 0;
            foreach (var neighbor in ring[..count])
            {
                if (neighbor != observer && occupied.Contains(neighbor) &&
                    (observer is null || map.Distance(observer.Value, neighbor) <= hyperparameters.SightRange))
                {
                    sum += OccupancyDelta(hyperparameters, neighbor, wind);
                }
            }
            score += sum * (Scale / FrontParts / distance);
        }
        return score;
    }

    // Switching from empty to occupied doubles each signed weight, including the quarter-weight flanks.
    private static int OccupancyDelta(HuddleHyperparameters weights, PenguinPosition bird,
        (PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) wind)
    {
        var delta = 2 * FrontParts * weights.NeighborWeight;
        if (bird == wind.Front)
        {
            return delta + 2 * FrontParts * weights.WindWeight;
        }
        if (bird == wind.Left || bird == wind.Right)
        {
            return delta + 2 * weights.WindWeight;
        }
        return delta;
    }

    /// <summary>The score of a cell with no bird in any scored ring, the starting point of <see cref="FieldScore"/>.</summary>
    private static int EmptyScore(HuddleHyperparameters hyperparameters, Weather weather)
    {
        var emptyScore = 0;
        var depth = Math.Min((int)hyperparameters.SightRange, Rings);
        var windy = weather.WindSpeedMetersPerSecond > 0;
        for (var distance = 1; distance <= depth; distance++)
        {
            emptyScore -= (6 * distance * FrontParts * hyperparameters.NeighborWeight + (windy ? WindParts * hyperparameters.WindWeight : 0)) *
                (Scale / FrontParts / distance);
        }
        return emptyScore;
    }
}
