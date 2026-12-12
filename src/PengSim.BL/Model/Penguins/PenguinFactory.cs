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
            PenguinKind.Huddle => new HuddlePenguin(id, resolved),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown penguin kind.")
        };
    }
}
