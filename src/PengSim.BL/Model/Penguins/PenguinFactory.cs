using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <inheritdoc />
public sealed class PenguinFactory : IPenguinFactory
{
    /// <inheritdoc />
    public IPenguin Create(PenguinKind kind, ushort id)
    {
        return kind switch
        {
            PenguinKind.CenterApproaching => new CenterApproachingPenguin(id),
            PenguinKind.Huddling => new HuddlingPenguin(id),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown penguin kind.")
        };
    }
}
