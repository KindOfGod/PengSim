namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 7. Like kind 6, but ranks targets first by the number of visible birds within three steps, then by score.
/// A target must beat the current cell on that ranking.
/// </summary>
internal sealed class DensityHuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : WellbeingPenguin(id, hyperparameters)
{
    private protected override (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: false);
        var threshold = (CountNearbyBirds(context, context.Current), context.CurrentScore);
        var target = SelectTarget(context, targets, threshold, (cell, score) => (CountNearbyBirds(context, cell), score));
        return ApproachTarget(context, freeNeighbors, target);
    }
}
