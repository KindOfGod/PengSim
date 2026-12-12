using System.Collections.Concurrent;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Scores local fields and shared shelter targets for one frozen step.</summary>
internal static class HuddleScoring
{
    /// <summary>The number of rings around a cell that contribute to its score.</summary>
    public const int Rings = 5;

    /// <summary>The common multiple of 1 through 5, so every 1/d ring weight is a whole number.</summary>
    public const int Scale = 60;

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

        // An occupied slot becomes empty, so +weight changes to -weight.
        var contribution = (int)weights.NeighborWeight;
        if (context.Weather.WindSpeedMetersPerSecond > 0 &&
            context.Map.GetCellInDirection(cell, context.Weather.UpwindDirection, (ushort)distance) == context.Current)
        {
            contribution += weights.WindWeight;
        }
        return score - 2 * contribution * (Scale / distance);
    }

    /// <summary>
    /// Scores a cell over the weighted rings within sight: +w/d for an occupied slot and −w/d for an empty or
    /// off-map one, with w the neighbor weight, plus ± wind weight/d for the upwind slot in wind. A null observer scores the full target rings.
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
            var upwind = windy ? map.GetCellInDirection(cell, weather.UpwindDirection, distance) : null;
            var sum = 0;
            foreach (var neighbor in ring[..count])
            {
                if (neighbor != observer && occupied.Contains(neighbor) &&
                    (observer is null || map.Distance(observer.Value, neighbor) <= hyperparameters.SightRange))
                {
                    sum += 2 * hyperparameters.NeighborWeight;
                    if (neighbor == upwind)
                    {
                        sum += 2 * hyperparameters.WindWeight;
                    }
                }
            }
            score += sum * (Scale / distance);
        }
        return score;
    }

    /// <summary>The score of a cell with no bird in any scored ring, the starting point of <see cref="FieldScore"/>.</summary>
    private static int EmptyScore(HuddleHyperparameters hyperparameters, Weather weather)
    {
        var emptyScore = 0;
        var depth = Math.Min((int)hyperparameters.SightRange, Rings);
        var windy = weather.WindSpeedMetersPerSecond > 0;
        for (var distance = 1; distance <= depth; distance++)
        {
            emptyScore -= (6 * distance * hyperparameters.NeighborWeight + (windy ? hyperparameters.WindWeight : 0)) *
                (Scale / distance);
        }
        return emptyScore;
    }
}
