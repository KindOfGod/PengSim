namespace PengSim.BL.Model.Penguins;

/// <summary>
/// The hyperparameters of the huddle kind, fixed for a whole run.
/// </summary>
/// <param name="NeighborWeight">The weight of a nearby bird, or of its absence, in a field score.</param>
/// <param name="WindWeight">The extra weight of a bird, or of its absence, on the upwind side.</param>
/// <param name="SightRange">How far a bird sees, in hex steps. At least 1.</param>
/// <param name="ForecastSteps">How many steps ahead a bird checks that its wellbeing stays positive. At least 1.</param>
public readonly record struct HuddleHyperparameters(ushort NeighborWeight, ushort WindWeight, ushort SightRange, ushort ForecastSteps = 4)
{
    /// <summary>The number of hyperparameters. Their fixed order is neighbor weight, wind weight, sight range, forecast steps.</summary>
    public const int Count = 4;

    /// <summary>The names of the hyperparameters in their fixed order, as the CLI, the replay file and the editor show them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["neighbor_weight", "wind_weight", "sight_range", "forecast_steps"];

    /// <summary>Starting hyperparameters of the huddle kind.</summary>
    public static HuddleHyperparameters Default { get; } = new(2, 1, 15);

    /// <summary>Divides both weights by X + Y so that only their ratio affects scoring.</summary>
    internal (double Neighbor, double Wind) NormalizeWeights()
    {
        var totalWeight = (double)NeighborWeight + WindWeight;
        if (totalWeight == 0)
        {
            return (0, 0);
        }

        return (NeighborWeight / totalWeight, WindWeight / totalWeight);
    }

    /// <summary>Returns the values in their fixed order.</summary>
    public IReadOnlyList<ushort> ToList()
    {
        return [NeighborWeight, WindWeight, SightRange, ForecastSteps];
    }

    /// <summary>
    /// Returns a copy whose first values, in the fixed order, are replaced by <paramref name="values"/>. Throws an
    /// <see cref="ArgumentOutOfRangeException"/> for more than <see cref="Count"/> values.
    /// </summary>
    public HuddleHyperparameters WithLeading(IReadOnlyList<ushort> values)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(values.Count, Count, nameof(values));
        var merged = ToList().ToArray();
        for (var index = 0; index < values.Count; index++)
        {
            merged[index] = values[index];
        }
        return new HuddleHyperparameters(merged[0], merged[1], merged[2], merged[3]);
    }
}
