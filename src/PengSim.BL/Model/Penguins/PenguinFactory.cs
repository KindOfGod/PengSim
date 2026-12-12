using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <inheritdoc />
public sealed class PenguinFactory : IPenguinFactory
{
    /// <inheritdoc />
    public IPenguin Create(PenguinKind kind, ushort id, HuddleHyperparameters? hyperparameters = null)
    {
        var resolved = hyperparameters ?? kind.DefaultHyperparameters();
        return kind switch
        {
            PenguinKind.CenterApproaching => new CenterApproachingPenguin(id),
            PenguinKind.LegacyHuddle => new LegacyHuddlePenguin(id, resolved),
            PenguinKind.MinimalHuddle => new MinimalHuddlePenguin(id, resolved),
            PenguinKind.PersistentHuddle => new PersistentHuddlePenguin(id, resolved),
            PenguinKind.DirectHuddle => new DirectHuddlePenguin(id, resolved),
            PenguinKind.ReevaluatingHuddle => new ReevaluatingHuddlePenguin(id, resolved),
            PenguinKind.DensityHuddle => new DensityHuddlePenguin(id, resolved),
            PenguinKind.ShelterHuddle => new ShelterHuddlePenguin(id, resolved),
            PenguinKind.LeewardHuddle => new LeewardHuddlePenguin(id, resolved),
            PenguinKind.WindFollowingHuddle => new WindFollowingHuddlePenguin(id, resolved),
            PenguinKind.DenseEdgeHuddle => new DenseEdgeHuddlePenguin(id, resolved),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown penguin kind.")
        };
    }
}
