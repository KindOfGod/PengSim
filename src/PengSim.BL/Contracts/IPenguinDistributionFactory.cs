using PengSim.BL.Model.Distributions;

namespace PengSim.BL.Contracts;

/// <summary>Creates the start distribution of a run from its kind.</summary>
public interface IPenguinDistributionFactory
{
    /// <summary>
    /// Creates the distribution of <paramref name="kind"/> on <paramref name="map"/>. It draws only from
    /// <paramref name="random"/>, which must be the run's shared random source.
    /// The optional <paramref name="initialMargin"/> excludes that many outer rings during placement.
    /// Throws an <see cref="ArgumentOutOfRangeException"/> for an unknown kind or an inset without cells.
    /// </summary>
    IPenguinDistribution Create(PenguinDistribution kind, IHexMap map, Random random, ushort initialMargin = 0);
}
