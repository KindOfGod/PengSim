using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Contracts;

/// <summary>Creates penguins of a requested kind.</summary>
public interface IPenguinFactory
{
    /// <summary>
    /// Creates a penguin of <paramref name="kind"/> with the given ID, starting at 1.
    /// Throws an <see cref="ArgumentOutOfRangeException"/> for an unknown kind.
    /// </summary>
    IPenguin Create(PenguinKind kind, ushort id);

    /// <summary>Creates a thermal penguin with the movement priorities and microclimate of this run.</summary>
    IPenguin CreateThermal(ushort id, ThermalRuleSettings settings);
}
