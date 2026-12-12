namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 8. Like kind 6, but scores each target from the target itself, so birds beyond sight of the current cell
/// count toward its shelter.
/// </summary>
internal sealed class ShelterHuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : WellbeingPenguin(id, hyperparameters)
{
    private protected override bool ScoresTargetsFromTarget => true;

    private protected override (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: false);
        var target = SelectTarget(context, targets, (0, context.CurrentScore), (_, score) => (0, score));
        return ApproachTarget(context, freeNeighbors, target);
    }
}
