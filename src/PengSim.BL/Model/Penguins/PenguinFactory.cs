using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <inheritdoc />
public sealed class PenguinFactory : IPenguinFactory
{
    /// <inheritdoc />
    public IPenguin Create(PenguinKind kind, ushort id, HuddleSettings? huddle = null)
    {
        return kind switch
        {
            PenguinKind.CenterApproaching => new CenterApproachingPenguin(id),
            PenguinKind.MinimalHuddle => new WellbeingPenguin(id, huddle ?? HuddleSettings.Default),
            PenguinKind.PersistentHuddle or PenguinKind.DirectHuddle or PenguinKind.ReevaluatingHuddle or PenguinKind.DensityHuddle or PenguinKind.ShelterHuddle => new WellbeingPenguin(id, huddle ?? HuddleSettings.Default, kind),
            PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle => new WellbeingPenguin(id, huddle ?? HuddleSettings.LeewardDefault, kind),
            PenguinKind.LegacyHuddle => new MinimalHuddlePenguin(id, huddle ?? HuddleSettings.Default),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown penguin kind.")
        };
    }
}
