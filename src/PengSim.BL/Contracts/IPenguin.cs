using PengSim.BL.Model;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Contracts;

/// <summary>A penguin in one simulation, which decides where it moves in each step.</summary>
public interface IPenguin : ILoggable
{
    /// <summary>
    /// Gets the penguin's ID, starting at 1. Its position in every <see cref="ISimulationStep"/>
    /// is at index <c>Id - 1</c>.
    /// </summary>
    ushort Id { get; }
    
    /// <summary>
    /// Ranks the current cell and its on-map neighbors using the shared start-of-step
    /// positions and weather. Choices are in descending preference, with nulls for missing neighbors.
    /// </summary>
    internal DesiredMoves GetDesiredMoves(ISimulationStep start, Weather weather);
}
