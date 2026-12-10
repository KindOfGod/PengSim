namespace PengSim.BL.Model.Penguins;

/// <summary>Abstract weights for social contact (X) and extra upwind cover (Y), and sight in hex steps (Z).</summary>
public readonly record struct HuddleSettings(ushort NeighborWeight, ushort WindWeight, ushort SightRange)
{
    /// <summary>Starting values for tuning the movement rule.</summary>
    public static HuddleSettings Default { get; } = new(2, 1, 10);
}
