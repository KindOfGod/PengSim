namespace PengSim.BL.Model.Penguins;

/// <summary>
/// The hyperparameters of the huddle kinds, fixed for a whole run.
/// </summary>
/// <param name="NeighborWeight">The weight of a nearby bird, or of its absence, in a field score.</param>
/// <param name="WindWeight">The extra weight of a bird, or of its absence, on the upwind side.</param>
/// <param name="SightRange">How far a bird sees, in hex steps. At least 1.</param>
/// <param name="ForecastSteps">How many steps ahead a bird checks that its wellbeing stays positive. At least 1.</param>
public readonly record struct HuddleHyperparameters(ushort NeighborWeight, ushort WindWeight, ushort SightRange, ushort ForecastSteps = 4)
{
    /// <summary>Starting hyperparameters for most huddle kinds.</summary>
    public static HuddleHyperparameters Default { get; } = new(2, 1, 10);

    /// <summary>Starting hyperparameters for the leeward kinds, with a wider sight range.</summary>
    public static HuddleHyperparameters LeewardDefault { get; } = Default with { SightRange = 15 };
}
