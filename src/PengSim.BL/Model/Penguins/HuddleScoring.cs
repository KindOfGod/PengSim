using System.Collections.Concurrent;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Scores local fields and shared shelter targets for one frozen step.</summary>
internal static class HuddleScoring
{
    /// <summary>The number of rings around a cell that contribute to its score.</summary>
    public const int Rings = 5;

    public const double FlankWeight = 0.25;

    public static double RingWeight(int distance)
    {
        return 1.0 / (distance * distance);
    }

    /// <summary>Share the full target score and remove the observer's contribution as it vacates its cell.</summary>
    public static double TargetScore(HuddleHyperparameters weights, ShelterContext context, PenguinPosition cell,
        ConcurrentDictionary<PenguinPosition, double> scores)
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
        return score - ObserverContribution(weights, context.Weather, context.Current, wind) * RingWeight(distance);
    }

    /// <summary>
    /// Occupied cells give the full reward. Cold and wind multiply only their respective
    /// exposure penalties. A null observer scores the full rings for the shared target cache.
    /// </summary>
    public static double FieldScore(HuddleHyperparameters hyperparameters, IHexMap map, PenguinPosition cell, PenguinPosition? observer,
        IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        var score = 0.0;
        var windy = weather.WindHundredths > 0 && hyperparameters.WindWeight > 0;
        var neighborGain = hyperparameters.NeighborWeight * (1 + weather.ColdStrength);
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * Rings];
        for (ushort distance = 1; distance <= Rings; distance++)
        {
            var count = map.GetRing(cell, distance, ring);
            // Count all neighbor slots as exposed until an occupied cell is found.
            var sum = -6 * distance * hyperparameters.NeighborWeight * weather.ColdStrength;
            foreach (var neighbor in ring[..count])
            {
                if (neighbor != observer && occupied.Contains(neighbor))
                {
                    sum += neighborGain;
                }
            }
            if (windy)
            {
                var wind = map.GetRingTriplet(cell, weather.UpwindDirection, distance);
                sum += hyperparameters.WindWeight * WindCover(wind, observer, occupied, weather.WindStrength);
            }
            score += sum * RingWeight(distance);
        }
        return score;
    }

    private static double WindCover((PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) wind,
        PenguinPosition? observer, IReadOnlySet<PenguinPosition> occupied, double windStrength)
    {
        return Slot(wind.Front) + FlankWeight * (Slot(wind.Left) + Slot(wind.Right));

        double Slot(PenguinPosition? position)
        {
            return position is { } cell && cell != observer && occupied.Contains(cell) ? 1 : -windStrength;
        }
    }

    // Removing the observer from a cached field turns its occupied slot into an exposed one.
    private static double ObserverContribution(HuddleHyperparameters weights, Weather weather, PenguinPosition bird,
        (PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) wind)
    {
        var delta = weights.NeighborWeight * (1 + weather.ColdStrength);
        var windGain = weights.WindWeight * (1 + weather.WindStrength);
        if (bird == wind.Front)
        {
            return delta + windGain;
        }
        if (bird == wind.Left || bird == wind.Right)
        {
            return delta + FlankWeight * windGain;
        }
        return delta;
    }
}
