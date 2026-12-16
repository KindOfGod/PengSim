using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <summary>The base of every penguin kind; a kind ranks its moves and may optionally draw randomness or settle.</summary>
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

    /// <summary>Draws nothing by default.</summary>
    private protected virtual void PrepareStep(Random random)
    {
    }

    /// <summary>Ranks the moves, best first, ending with the current cell.</summary>
    private protected abstract IReadOnlyList<PenguinPosition> RankMoves(StepState state);

    /// <summary>Does nothing by default.</summary>
    private protected virtual void Settle(StepState state)
    {
    }

    /// <summary>Returns this penguin's cell in <paramref name="state"/>.</summary>
    private protected PenguinPosition PositionIn(StepState state)
    {
        return state.Positions[Id - 1];
    }
}
