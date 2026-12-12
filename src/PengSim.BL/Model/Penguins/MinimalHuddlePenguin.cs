namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 3. Searches free paths of up to sight-range steps to the nearest group-edge cell that sustains wellbeing, otherwise to
/// the nearest one better than its best local field. It picks a new target every turn.
/// </summary>
internal sealed class MinimalHuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : WellbeingPenguin(id, hyperparameters)
{
    private protected override (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: false);
        return FindPathToBetterShelter(context, freeNeighbors, targets);
    }
}
