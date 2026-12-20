namespace PengSim.BL.Model.Penguins;

/// <summary>The decision stage of a final penguin's last plan, logged as <c>planning_stage</c>.</summary>
internal enum PlanningStage
{
    /// <summary>It stays because its own field keeps it warm or no neighbor is free.</summary>
    Stay = 0,

    /// <summary>It steps to the free neighbor with the best score among those that keep it warm.</summary>
    Local = 1,

    /// <summary>It takes one step toward the best reachable free field next to a penguin in sight.</summary>
    Shelter = 2,

    /// <summary>In a crowd, it steps downwind, or stays when there is no wind.</summary>
    EdgeFollowing = 3,

    /// <summary>It tries every neighbor, free or not, in its seeded direction order.</summary>
    Exploring = 4,
}
