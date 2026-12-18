using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Rates how warm a field is: open gaps and wind on the five surrounding rings cost warmth, and birds there give
/// shelter. Ring d counts 1/d², so closer rings count more.
/// </summary>
internal static class HuddleScoring
{
    /// <summary>The number of rings around a field that count, whatever the sight range.</summary>
    public const int Rings = 5;

    /// <summary>How much each side cell of a ring's upwind cell counts; the upwind cell counts fully.</summary>
    public const double FlankWeight = 0.25;

    /// <summary>Returns the weight of ring <paramref name="distance"/>: 1 / distance².</summary>
    public static double RingWeight(int distance)
    {
        return 1.0 / (distance * distance);
    }

    /// <summary>Rates the field, leaving out the bird <paramref name="without"/>.</summary>
    public static double FieldScore(HuddleHyperparameters settings, StepState state, PenguinPosition cell,
        PenguinPosition? without = null)
    {
        var (map, _, occupied, weather) = state;
        var (neighborShare, windShare) = settings.NormalizeWeights();
        var windy = weather.WindHundredths > 0 && windShare > 0;
        var birdShelter = neighborShare * (1 + weather.ColdStrength);
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * Rings];

        var score = 0.0;
        for (ushort distance = 1; distance <= Rings; distance++)
        {
            // Start fully exposed, then let every other bird close its gap.
            var ringScore = -6 * distance * neighborShare * weather.ColdStrength;
            var count = map.GetRing(cell, distance, ring);
            foreach (var bird in ring[..count])
            {
                if (bird != without && occupied.Contains(bird))
                {
                    ringScore += birdShelter;
                }
            }

            if (windy)
            {
                var windward = map.GetRingTriplet(cell, weather.UpwindDirection, distance);
                ringScore += windShare * WindCover(windward, without, occupied, weather.WindStrength);
            }

            // The shares already include 1 / (X + Y). Each ring also counts as 1 / d².
            score += ringScore * RingWeight(distance);
        }

        return score;
    }

    /// <summary>
    /// Same as <c>FieldScore(settings, state, cell, without: bird)</c>, but reuses the shared full score of the
    /// field and only subtracts the bird's share.
    /// </summary>
    public static double FieldScoreWithout(HuddleHyperparameters settings, StepState state, PenguinPosition cell,
        PenguinPosition bird)
    {
        var fullScore = state.FieldScores.GetOrAdd(cell,
            static (target, arguments) => FieldScore(arguments.settings, arguments.state, target), (settings, state));

        var (map, _, _, weather) = state;
        var distance = map.Distance(cell, bird);
        if (distance == 0 || distance > Rings)
        {
            return fullScore;
        }

        var windward = weather.WindHundredths > 0
            ? map.GetRingTriplet(cell, weather.UpwindDirection, (ushort)distance)
            : default;
        return fullScore - BirdShelter(settings, weather, bird, windward) * RingWeight(distance);
    }

    /// <summary>Returns the wind cover of one ring: +1 per sheltered slot, −wind strength per open or off-map slot.</summary>
    private static double WindCover((PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) windward,
        PenguinPosition? without, IReadOnlySet<PenguinPosition> occupied, double windStrength)
    {
        return Slot(windward.Front) + FlankWeight * (Slot(windward.Left) + Slot(windward.Right));

        double Slot(PenguinPosition? position)
        {
            return position is { } cell && cell != without && occupied.Contains(cell) ? 1 : -windStrength;
        }
    }

    /// <summary>Returns the warmth one bird on a ring adds; it adds more on the upwind cell or its sides.</summary>
    private static double BirdShelter(HuddleHyperparameters settings, Weather weather, PenguinPosition bird,
        (PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) windward)
    {
        var (neighborShare, windShare) = settings.NormalizeWeights();
        var shelter = neighborShare * (1 + weather.ColdStrength);
        var windShelter = windShare * (1 + weather.WindStrength);
        if (bird == windward.Front)
        {
            return shelter + windShelter;
        }

        if (bird == windward.Left || bird == windward.Right)
        {
            return shelter + FlankWeight * windShelter;
        }

        return shelter;
    }
}
