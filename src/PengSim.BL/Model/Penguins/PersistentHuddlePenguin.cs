namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 4. Like kind 3, but keeps its last target while it is still a reachable group-edge cell that beats the
/// current field.
/// </summary>
internal sealed class PersistentHuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : WellbeingPenguin(id, hyperparameters)
{
    private protected override (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: false);
        if (context.PreviousTarget is { } target && targets.TryGetValue(target, out var score) && score > context.CurrentScore
            && FindPathToTarget(context, freeNeighbors, targets, target) is { } retained)
        {
            return retained;
        }
        return FindPathToBetterShelter(context, freeNeighbors, targets);
    }
}
