using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Distributions;

/// <inheritdoc />
public sealed class PenguinDistributionFactory : IPenguinDistributionFactory
{
    /// <inheritdoc />
    public IPenguinDistribution Create(PenguinDistribution kind, IHexMap map, Random random, ushort initialMargin = 0)
    {
        var placementMap = map.Inset(initialMargin);
        IPenguinDistribution distribution = kind switch
        {
            PenguinDistribution.Uniform => new UniformDistribution(placementMap, random),
            PenguinDistribution.Cluster => new ClusterDistribution(placementMap),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown penguin distribution.")
        };
        return initialMargin == 0 ? distribution : new InsetDistribution(distribution, initialMargin);
    }

    private sealed class InsetDistribution(IPenguinDistribution distribution, ushort margin) : IPenguinDistribution
    {
        public PenguinPosition Sample()
        {
            var local = distribution.Sample();
            return new PenguinPosition(checked((ushort)(local.Q + margin)), checked((ushort)(local.R + margin)));
        }
    }
}
