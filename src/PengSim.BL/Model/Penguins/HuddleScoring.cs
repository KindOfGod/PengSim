using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Rates how warm a cell is for a huddle penguin: positive means the penguin warms up there, negative means it
/// cools down.
/// </summary>
/// <remarks>
/// The rating looks at the <see cref="Rings"/> rings of cells around the cell, whatever the penguin's sight range.
/// Ring d counts 1/d², so close neighbors matter most. Every ring starts fully exposed:
/// <list type="bullet">
/// <item>Cold: each of the 6·d cells on the ring is an open gap.</item>
/// <item>Wind: the ring's cell straight upwind counts fully and its two side cells a quarter each. Off-map cells
/// stay exposed.</item>
/// </list>
/// Each bird on the ring closes its gap and adds warmth. A bird on the upwind cell or a side cell also
/// blocks the wind there and adds extra warmth. Without wind or wind weight the wind part is zero.
/// </remarks>
internal static class HuddleScoring
{
    /// <summary>The number of rings around a cell that count for its rating.</summary>
    public const int Rings = 5;

    /// <summary>How much each of the two side cells of a ring's upwind cell counts, relative to the upwind cell.</summary>
    public const double FlankWeight = 0.25;

    /// <summary>Returns the weight of ring <paramref name="distance"/>: 1 / distance².</summary>
    public static double RingWeight(int distance)
    {
        return 1.0 / (distance * distance);
    }

    /// <summary>
    /// Rates <paramref name="cell"/> in <paramref name="state"/> for a penguin with <paramref name="settings"/>.
    /// </summary>
    /// <param name="settings">The penguin's weights.</param>
    /// <param name="state">Where all birds stand, and the weather.</param>
    /// <param name="cell">The cell to rate.</param>
    /// <param name="without">
    /// A bird that is left out, or null. A penguin that rates another cell leaves itself out, because it would
    /// leave its current cell to go there.
    /// </param>
    public static double FieldScore(HuddleHyperparameters settings, StepState state, PenguinPosition cell,
        PenguinPosition? without = null)
    {
        var (map, _, occupied, weather) = state;
        var windy = weather.WindHundredths > 0 && settings.WindWeight > 0;
        var birdShelter = settings.NeighborWeight * (1 + weather.ColdStrength);
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * Rings];

        var score = 0.0;
        for (ushort distance = 1; distance <= Rings; distance++)
        {
            // Start fully exposed: every cell of the ring is a cold gap.
            var ringScore = -6 * distance * settings.NeighborWeight * weather.ColdStrength;

            // Every bird on the ring closes its gap.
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
                ringScore += settings.WindWeight * WindCover(windward, without, occupied, weather.WindStrength);
            }

            score += ringScore * RingWeight(distance);
        }

        return score;
    }

    /// <summary>
    /// Rates <paramref name="cell"/> as if <paramref name="bird"/> were not there, like
    /// <c>FieldScore(settings, state, cell, without: bird)</c>. Many penguins rate the same cells in a step, so
    /// the full rating of each cell is computed once, shared through <see cref="StepState.FieldScores"/>, and
    /// only the bird's own share is taken away.
    /// </summary>
    public static double FieldScoreWithout(HuddleHyperparameters settings, StepState state, PenguinPosition cell,
        PenguinPosition bird)
    {
        var fullScore = state.FieldScores.GetOrAdd(cell,
            static (target, arguments) => FieldScore(arguments.settings, arguments.state, target), (settings, state));

        // The bird only counted if it stood on one of the rated rings.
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

    /// <summary>
    /// Sums the wind slots of one ring: the upwind cell counts fully and each side cell a quarter. A slot gives +1
    /// when another bird stands there and −wind strength when it is open or off the map.
    /// </summary>
    private static double WindCover((PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) windward,
        PenguinPosition? without, IReadOnlySet<PenguinPosition> occupied, double windStrength)
    {
        return Slot(windward.Front) + FlankWeight * (Slot(windward.Left) + Slot(windward.Right));

        double Slot(PenguinPosition? position)
        {
            return position is { } cell && cell != without && occupied.Contains(cell) ? 1 : -windStrength;
        }
    }

    /// <summary>
    /// How much one bird on a ring adds: it cancels the cold of its gap and adds a fixed reward. A bird on the
    /// upwind cell or a side cell does the same for the wind, a side cell a quarter as strongly.
    /// </summary>
    private static double BirdShelter(HuddleHyperparameters settings, Weather weather, PenguinPosition bird,
        (PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) windward)
    {
        var shelter = settings.NeighborWeight * (1 + weather.ColdStrength);
        var windShelter = settings.WindWeight * (1 + weather.WindStrength);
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
