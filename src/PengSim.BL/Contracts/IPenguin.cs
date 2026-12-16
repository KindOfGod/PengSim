using PengSim.BL.Model;

namespace PengSim.BL.Contracts;

/// <summary>
/// A penguin in one simulation. In every step the simulation calls, in this order:
/// <see cref="PrepareStep"/> for each penguin in ID order, <see cref="GetDesiredMoves"/> for all penguins in
/// parallel, and, once every move is resolved, <see cref="Settle"/> for all penguins in parallel.
/// </summary>
public interface IPenguin : ILoggable
{
    /// <summary>
    /// Gets the penguin's ID, starting at 1. Its position in every <see cref="ISimulationStep"/>
    /// is at index <c>Id - 1</c>.
    /// </summary>
    ushort Id { get; }

    /// <summary>
    /// Draws the random numbers the penguin needs for this step from the run's shared random source.
    /// It is called one penguin after another in ID order, so the draws are the same in every replay.
    /// </summary>
    internal void PrepareStep(Random random);

    /// <summary>
    /// Ranks the cells the penguin wants to move to, best first, using the colony at the start of the step.
    /// The list contains the penguin's current cell. Cells after it are never tried, because staying always works.
    /// It may run in parallel with other penguins, so it must only read <paramref name="state"/>.
    /// </summary>
    internal IReadOnlyList<PenguinPosition> GetDesiredMoves(StepState state);

    /// <summary>Lets the penguin react to where the colony ended up after all moves of the step.</summary>
    internal void Settle(StepState state);
}
