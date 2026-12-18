using PengSim.BL.Model;

namespace PengSim.BL.Contracts;

/// <summary>A penguin that decides each step where it wants to move.</summary>
public interface IPenguin : ILoggable
{
    /// <summary>Gets the penguin's ID, starting at 1; its position is at index <c>Id - 1</c>.</summary>
    ushort Id { get; }

    /// <summary>Draws this step's random numbers; called in ID order so replays match.</summary>
    internal void PrepareStep(Random random);

    /// <summary>Ranks the cells it wants to move to, best first, ending with its current cell.</summary>
    internal IReadOnlyList<PenguinPosition> GetDesiredMoves(StepState state);

    /// <summary>Lets the penguin react to where the colony ended up after the step.</summary>
    internal void Settle(StepState state);
}
