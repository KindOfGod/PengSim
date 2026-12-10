using PengSim.BL.Model;

namespace PengSim.BL.Contracts;

/// <summary>A penguin that prepares its preferences before parallel planning starts.</summary>
internal interface IPreparedPenguin : IPenguin
{
    /// <summary>Reads the start occupancy during planning and draws tie breakers from the shared run generator in ID order.</summary>
    void PrepareMoves(IReadOnlySet<PenguinPosition> occupied, Random random);
}
