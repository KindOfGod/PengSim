using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Distributions;

/// <inheritdoc />
public sealed class PenguinDistributionFactory : IPenguinDistributionFactory
{
    /// <inheritdoc />
    public IPenguinDistribution Create(PenguinDistribution kind, IHexMap map, Random random)
    {
        return kind switch
        {
            PenguinDistribution.Uniform => new UniformDistribution(map, random),
            PenguinDistribution.Cluster => new ClusterDistribution(map),
            PenguinDistribution.CenteredUniform => new CenteredUniformDistribution(map, random),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown penguin distribution.")
        };
    }
}
