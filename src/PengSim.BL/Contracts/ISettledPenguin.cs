using PengSim.BL.Model;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Contracts;

/// <summary>A penguin whose state depends on the positions actually reached by the colony.</summary>
internal interface ISettledPenguin : IPenguin
{
    /// <summary>
    /// Observes a completed placement or move before the frame is logged. A null previous position marks
    /// initial placement. The occupancy set is also safe to read during the next parallel planning phase.
    /// Random draws for that phase must be made here, in ID order on the simulation thread.
    /// </summary>
    void ObservePosition(IHexMap map, PenguinPosition? previous, PenguinPosition current,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, Random random);
}
