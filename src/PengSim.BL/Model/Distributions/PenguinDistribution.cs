namespace PengSim.BL.Model.Distributions;

/// <summary>How penguins are placed on the map before the first iteration.</summary>
public enum PenguinDistribution
{
    /// <summary>Every cell on the map is equally likely.</summary>
    Uniform,

    /// <summary>Fills the cells closest to (m/2, m/2) first, with m = min(MaxQ, MaxR), without randomness.</summary>
    Cluster,

    /// <summary>Samples uniformly from the central hexagon with half the side lengths, rounded up.</summary>
    CenteredUniform,
}
