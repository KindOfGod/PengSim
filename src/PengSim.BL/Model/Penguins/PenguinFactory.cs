using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <summary>Creates penguins by <see cref="PenguinKind"/>. Use the shared <see cref="Instance"/>.</summary>
internal sealed class PenguinFactory : IPenguinFactory
{
    /// <summary>Gets the single factory instance.</summary>
    public static IPenguinFactory Instance { get; } = new PenguinFactory();

    private PenguinFactory()
    {
    }

    /// <inheritdoc />
    public IPenguin Create(PenguinKind kind, ushort id)
    {
        switch (kind)
        {
            case PenguinKind.CenterApproaching:
                return new CenterApproachingPenguin(id);
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown penguin kind.");
        }
    }
}
