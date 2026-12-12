namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 11. Gathers first, then follows the edge. In a crowd it behaves like kind 10. Outside a crowd it does not
/// follow edges and accepts any better target, including cells next to a single bird. Targets that sustain wellbeing
/// always rank first.
/// </summary>
internal sealed class DenseEdgeHuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : WellbeingPenguin(id, hyperparameters)
{
    private const int CrowdRadius = 2;
    private const int MinimumCrowd = 8;

    private protected override bool ScoresTargetsFromTarget => true;

    private protected override (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var gathering = context.EdgeStep is null;
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: gathering);
        var target = SelectTarget(context, targets, (0, context.CurrentScore), (cell, score) =>
        {
            var sustains = SustainsWellbeing(score);
            if (score <= context.CurrentScore || (!gathering && !sustains))
            {
                return null;
            }
            return (sustains ? 1 : 0, score + LeewardBonus(context, cell));
        });
        return ApproachTarget(context, freeNeighbors, target);
    }

    private protected override PenguinPosition? FindEdgeStep(ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        if (CountNearbyBirds(context, context.Current, CrowdRadius) < MinimumCrowd)
        {
            return null;
        }
        return FollowGroupEdge(context, freeNeighbors);
    }
}
