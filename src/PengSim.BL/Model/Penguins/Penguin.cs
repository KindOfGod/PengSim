using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <summary>
/// The base of every penguin kind. A kind must say how it ranks its moves. It can also use randomness
/// (<see cref="PrepareStep"/>) or remember how the step went (<see cref="Settle"/>); by default it does neither.
/// </summary>
public abstract class Penguin(ushort id) : IPenguin
{
    /// <inheritdoc />
    public ushort Id { get; } = id;

    /// <inheritdoc />
    public abstract IReadOnlyList<string> StateColumns { get; }

    /// <inheritdoc />
    public abstract void WriteState(Span<double> values);

    /// <inheritdoc />
    void IPenguin.PrepareStep(Random random)
    {
        PrepareStep(random);
    }

    /// <inheritdoc />
    IReadOnlyList<PenguinPosition> IPenguin.GetDesiredMoves(StepState state)
    {
        return RankMoves(state);
    }

    /// <inheritdoc />
    void IPenguin.Settle(StepState state)
    {
        Settle(state);
    }

    /// <summary>See <see cref="IPenguin.PrepareStep"/>. Draws nothing by default.</summary>
    private protected virtual void PrepareStep(Random random)
    {
    }

    /// <summary>See <see cref="IPenguin.GetDesiredMoves"/>.</summary>
    private protected abstract IReadOnlyList<PenguinPosition> RankMoves(StepState state);

    /// <summary>See <see cref="IPenguin.Settle"/>. Does nothing by default.</summary>
    private protected virtual void Settle(StepState state)
    {
    }

    /// <summary>Returns this penguin's cell in <paramref name="state"/>.</summary>
    private protected PenguinPosition PositionIn(StepState state)
    {
        return state.Positions[Id - 1];
    }
}
