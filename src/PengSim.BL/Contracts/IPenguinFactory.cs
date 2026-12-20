using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Contracts;

/// <summary>Creates penguins of a requested kind.</summary>
public interface IPenguinFactory
{
    /// <summary>
    /// Creates a penguin of <paramref name="kind"/> with the given ID, starting at 1. The final kind uses
    /// the supplied hyperparameters, or the kind's defaults when omitted.
    /// Throws an <see cref="ArgumentOutOfRangeException"/> for an unknown kind.
    /// </summary>
    IPenguin Create(PenguinKind kind, ushort id, HuddleHyperparameters? hyperparameters = null);
}
