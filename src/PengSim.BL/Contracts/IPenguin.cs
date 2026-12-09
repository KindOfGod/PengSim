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
    /// positions and weather. Choices are in descending preference, with nulls for missing or rejected cells.
    /// <paramref name="occupied"/> holds exactly the cells of <paramref name="start"/> and answers lookups in constant
    /// time. It must not change while penguins plan. A penguin may update its own state here, such as its body
    /// temperature, because every penguin is planned exactly once per step.
    /// </summary>
    internal DesiredMoves GetDesiredMoves(ISimulationStep start, IReadOnlySet<PenguinPosition> occupied, Weather weather);
}
