namespace PengSim.BL.Model.Penguins;

/// <summary>Kind 6. Like kind 5, but picks a new target every turn.</summary>
internal sealed class ReevaluatingHuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : WellbeingPenguin(id, hyperparameters)
{
    private protected override (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: false);
        var target = SelectTarget(context, targets, (0, context.CurrentScore), (_, score) => (0, score));
        return ApproachTarget(context, freeNeighbors, target);
    }
}
