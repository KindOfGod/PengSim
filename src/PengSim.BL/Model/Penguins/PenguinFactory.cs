using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <inheritdoc />
public sealed class PenguinFactory : IPenguinFactory
{
    /// <inheritdoc />
    public IPenguin Create(PenguinKind kind, ushort id, HuddleSettings? huddle = null)
    {
        var settings = huddle ?? kind.DefaultHuddleSettings();
        return kind switch
        {
            PenguinKind.CenterApproaching => new CenterApproachingPenguin(id),
            PenguinKind.LegacyHuddle => new LegacyHuddlePenguin(id, settings),
            PenguinKind.MinimalHuddle => new MinimalHuddlePenguin(id, settings),
            PenguinKind.PersistentHuddle => new PersistentHuddlePenguin(id, settings),
            PenguinKind.DirectHuddle => new DirectHuddlePenguin(id, settings),
            PenguinKind.ReevaluatingHuddle => new ReevaluatingHuddlePenguin(id, settings),
            PenguinKind.DensityHuddle => new DensityHuddlePenguin(id, settings),
            PenguinKind.ShelterHuddle => new ShelterHuddlePenguin(id, settings),
            PenguinKind.LeewardHuddle => new LeewardHuddlePenguin(id, settings),
            PenguinKind.WindFollowingHuddle => new WindFollowingHuddlePenguin(id, settings),
            PenguinKind.DenseEdgeHuddle => new DenseEdgeHuddlePenguin(id, settings),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown penguin kind.")
        };
    }
}
