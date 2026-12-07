using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Distributions;

/// <summary>Places penguins so that every cell on the map is equally likely.</summary>
/// <param name="map">The map the start cells lie on.</param>
/// <param name="random">The run's shared random source.</param>
public sealed class UniformDistribution(IHexMap map, Random random) : IPenguinDistribution
{
    /// <inheritdoc />
    public PenguinPosition Sample()
    {
        return map.GetRandomPosition(random);
    }
}
