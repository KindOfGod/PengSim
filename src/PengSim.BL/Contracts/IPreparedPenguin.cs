using System.Collections.Concurrent;
using PengSim.BL.Model;

namespace PengSim.BL.Contracts;

/// <summary>A penguin that prepares its preferences before parallel planning starts.</summary>
internal interface IPreparedPenguin : IPenguin
{
    /// <summary>Uses the frozen occupancy and shared target scores for this step and draws tie breakers in ID order.</summary>
    void PrepareMoves(IReadOnlySet<PenguinPosition> occupied, Random random,
        ConcurrentDictionary<PenguinPosition, double> targetScores);
}
