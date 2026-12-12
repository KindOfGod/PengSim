namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 9. Like kind 8, but only considers targets that beat the current field and adds the leeward bonus to their
/// score, so cells with more birds upwind than downwind win.
/// </summary>
internal sealed class LeewardHuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : WellbeingPenguin(id, hyperparameters)
{
    private protected override bool ScoresTargetsFromTarget => true;

    private protected override (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: false);
        var target = SelectTarget(context, targets, (0, context.CurrentScore), (cell, score) =>
        {
            if (score <= context.CurrentScore)
            {
                return null;
            }
            return (0, score + LeewardBonus(context, cell));
        });
        return ApproachTarget(context, freeNeighbors, target);
    }
}
