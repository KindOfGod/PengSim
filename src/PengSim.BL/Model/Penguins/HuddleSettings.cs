namespace PengSim.BL.Model.Penguins;

/// <summary>Abstract weights for social contact (X) and upwind cover (Y), sight in hex steps (Z), and the forecast horizon in turns (H).</summary>
public readonly record struct HuddleSettings(ushort NeighborWeight, ushort WindWeight, ushort SightRange, ushort ForecastSteps = 4)
{
    /// <summary>Starting values for tuning the movement rule.</summary>
    public static HuddleSettings Default { get; } = new(2, 1, 10);

    /// <summary>Starting values for the leeward target rule.</summary>
    public static HuddleSettings LeewardDefault { get; } = Default with { SightRange = 15 };
}
