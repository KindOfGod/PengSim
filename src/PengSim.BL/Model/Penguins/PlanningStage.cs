namespace PengSim.BL.Model.Penguins;

/// <summary>The decision stage of a final penguin's last plan, logged as <c>planning_stage</c>.</summary>
internal enum PlanningStage
{
    /// <summary>It stays because its own field keeps it warm or no neighbor is free.</summary>
    Stay = 0,

    /// <summary>It stays or steps to a neighbor whose forecast is positive, or it is boxed in.</summary>
    Local = 1,

    /// <summary>It heads for a visible shelter target.</summary>
    Shelter = 2,

    /// <summary>It follows the group edge downwind.</summary>
    EdgeFollowing = 3,

    /// <summary>It explores a free neighbor in its seeded direction order.</summary>
    Exploring = 4,
}
