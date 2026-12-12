namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 5. Picks the highest-scoring group-edge cell that beats the current field and steps straight toward it.
/// Keeps that target while it still beats the current field.
/// </summary>
internal sealed class DirectHuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : WellbeingPenguin(id, hyperparameters)
{
    private protected override (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: false);
        var target = KeptTarget(context, targets)
            ?? SelectTarget(context, targets, (0, context.CurrentScore), (_, score) => (0, score));
        return ApproachTarget(context, freeNeighbors, target);
    }

    private static PenguinPosition? KeptTarget(ShelterContext context, Dictionary<PenguinPosition, int> targets)
    {
        if (context.PreviousTarget is { } target && targets.TryGetValue(target, out var score) && score > context.CurrentScore)
        {
            return target;
        }
        return null;
    }
}
