namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 10. Like kind 9, but only accepts targets that sustain wellbeing. Without one it follows the group edge
/// downwind.
/// </summary>
internal sealed class WindFollowingHuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : WellbeingPenguin(id, hyperparameters)
{
    private protected override bool ScoresTargetsFromTarget => true;

    private protected override (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: false);
        var target = SelectTarget(context, targets, (0, context.CurrentScore), (cell, score) =>
        {
            if (score <= context.CurrentScore || !SustainsWellbeing(score))
            {
                return null;
            }
            return (0, score + LeewardBonus(context, cell));
        });
        return ApproachTarget(context, freeNeighbors, target);
    }

    private protected override PenguinPosition? FindEdgeStep(ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        return FollowGroupEdge(context, freeNeighbors);
    }
}
