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

    /// <summary>Common denominator of the squared distances 1, 4, 9, 16 and 25.</summary>
    private const int RingScale = 3600;
    public const int Scale = RingScale * FrontParts * Weather.NormalHundredths;

    public static int RingWeight(int distance)
    {
        return RingScale / (distance * distance);
    }

    /// <summary>Share the full target score and remove the observer's contribution as it vacates its cell.</summary>
    public static long TargetScore(HuddleHyperparameters weights, ShelterContext context, PenguinPosition cell,
        ConcurrentDictionary<PenguinPosition, long> scores)
    {
        var score = scores.GetOrAdd(cell, static (target, state) =>
        {
            var (settings, step) = state;
            return FieldScore(settings, step.Map, target, null, step.Occupied, step.Weather);
        }, (weights, context));

        var distance = context.Map.Distance(cell, context.Current);
        if (distance == 0 || distance > Rings)
        {
            return score;
        }

        var wind = context.Weather.WindHundredths > 0
            ? context.Map.GetRingTriplet(cell, context.Weather.UpwindDirection, (ushort)distance)
            : default;
        return score - OccupancyDelta(weights, context.Weather, context.Current, wind) * RingWeight(distance);
    }

    /// <summary>
    /// Occupied cells give the full reward. Cold and wind multiply only their respective
    /// exposure penalties. A null observer scores the full rings for the shared target cache.
    /// </summary>
    public static long FieldScore(HuddleHyperparameters hyperparameters, IHexMap map, PenguinPosition cell, PenguinPosition? observer,
        IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        var score = 0L;
        var windy = weather.WindHundredths > 0 && hyperparameters.WindWeight > 0;
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * Rings];
        for (ushort distance = 1; distance <= Rings; distance++)
        {
            var count = map.GetRing(cell, distance, ring);
            var wind = windy ? map.GetRingTriplet(cell, weather.UpwindDirection, distance) : default;
            // Start with every slot exposed, including off-map cells.
            var sum = -6L * distance * FrontParts * hyperparameters.NeighborWeight * weather.ColdHundredths
                      - (long)WindParts * hyperparameters.WindWeight * weather.WindHundredths;
            foreach (var neighbor in ring[..count])
            {
                if (neighbor != observer && occupied.Contains(neighbor))
                {
                    sum += OccupancyDelta(hyperparameters, weather, neighbor, wind);
                }
            }
            score += sum * RingWeight(distance);
        }
        return score;
    }

    // A bird cancels the exposure penalty and adds the unscaled shelter reward.
    private static long OccupancyDelta(HuddleHyperparameters weights, Weather weather, PenguinPosition bird,
        (PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) wind)
    {
        var delta = (long)FrontParts * weights.NeighborWeight * (Weather.NormalHundredths + weather.ColdHundredths);
        var windGain = weights.WindWeight * (Weather.NormalHundredths + weather.WindHundredths);
        if (bird == wind.Front)
        {
            return delta + FrontParts * windGain;
        }
        if (bird == wind.Left || bird == wind.Right)
        {
            return delta + windGain;
        }
        return delta;
    }
}
