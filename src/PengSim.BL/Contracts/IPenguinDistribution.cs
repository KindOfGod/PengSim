using PengSim.BL.Model;

namespace PengSim.BL.Contracts;

/// <summary>
/// Draws start cells for the penguins of one run according to one spatial distribution.
/// It draws only from the run's shared random source, so the same parameters always give the same placement.
/// </summary>
public interface IPenguinDistribution
{
    /// <summary>
    /// Draws one candidate start cell inside the map. The cell may already be occupied;
    /// the caller rejects it and draws again.
    /// </summary>
    PenguinPosition Sample();
}
